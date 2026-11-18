using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HutongGames.PlayMaker;
using Sincroniza.Core.Difficulty;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Every change the game makes to one enemy's health, with where it came from. The hooks are added after the
    /// mod's own, so they run first and see the damage the attack carried before any division, and the health
    /// read after the call shows what the enemy really lost.
    /// </summary>
    internal static class DamageLedger
    {
        internal sealed class Entry
        {
            public string Kind;
            public int Raw;
            public int Before;
            public int After;
            public float Time;
            public string Source;
            public bool Invincible;
            public int Lost => Before - After;
        }

        /// <summary>A hit the game received and whether it reached the damage at all, or was refused as invincible.</summary>
        internal static readonly List<string> Attempts = new List<string>();

        internal static readonly List<Entry> Entries = new List<Entry>();
        internal static string Enemy;
        private static bool _installed;

        internal static void Watch(string enemy)
        {
            Enemy = enemy;
            Entries.Clear();
            Attempts.Clear();
            if (_installed) return;
            _installed = true;
            On.HealthManager.Hit += (orig, health, hit) =>
            {
                var watched = Watched(health);
                var count = Entries.Count;
                var invincible = health.IsInvincible;
                orig(health, hit);
                if (watched) Attempts.Add(string.Format(CultureInfo.InvariantCulture, "{0:0.00}	{1}	{2}	{3}	{4}",
                    UnityEngine.Time.unscaledTime, KindOf(hit), SourceOf(hit), invincible ? "invincible" : "open", Entries.Count > count ? "damaged" : "refused"));
            };
            On.HealthManager.TakeDamage += (orig, health, hit) =>
            {
                var watched = Watched(health);
                var before = health.hp;
                var raw = Mathf.RoundToInt(hit.DamageDealt * hit.Multiplier);
                var kind = KindOf(hit);
                var invincible = health.IsInvincible;
                orig(health, hit);
                if (watched) Entries.Add(new Entry { Kind = kind, Raw = raw, Before = before, After = health.hp, Time = UnityEngine.Time.unscaledTime, Source = SourceOf(hit), Invincible = invincible });
            };
            On.HealthManager.ApplyExtraDamage += (orig, health, damage) =>
            {
                var watched = Watched(health);
                var before = health.hp;
                var invincible = health.IsInvincible;
                orig(health, damage);
                if (watched) Entries.Add(new Entry { Kind = "extra", Raw = damage, Before = before, After = health.hp, Time = UnityEngine.Time.unscaledTime, Source = "extra", Invincible = invincible });
            };
        }

        private static bool Watched(HealthManager health) =>
            Enemy != null && (health.name == Enemy || health.name == Enemy + "(Clone)");

        private static string SourceOf(HitInstance hit) =>
            hit.Source == null ? "none" : hit.Source.transform.root.name + "/" + hit.Source.name;

        // HKMP replays another player's slash under that player's object, which is not tagged as the local knight.
        private static string KindOf(HitInstance hit)
        {
            if (hit.AttackType == AttackTypes.Spell) return "spell";
            if (hit.AttackType != AttackTypes.Nail) return hit.AttackType.ToString().ToLowerInvariant();
            var root = hit.Source == null ? null : hit.Source.transform.root;
            return root != null && root.CompareTag("Player") ? "nail-local" : "nail-remote";
        }
    }

    public sealed class RecordDamageStep : IStep
    {
        private readonly string _enemy;
        public RecordDamageStep(string enemy) { _enemy = enemy; }
        public string Description => $"record every health change of {_enemy}";
        public void Start() => DamageLedger.Watch(_enemy);
        public StepResult Poll() => StepResult.Succeeded();
    }

    /// <summary>
    /// Replays the recorded damage through the same division the mod uses, from no carried fraction, and requires
    /// each change in health to match it exactly, with every listed kind of attack seen at least once.
    /// </summary>
    public sealed class ExpectDamageShareStep : IStep
    {
        private readonly int _players;
        private readonly string[] _kinds;
        private readonly string[] _refused;
        private readonly string _folder;

        /// <param name="refused">Kinds of attack that must also have been refused by an invincible enemy at least once.</param>
        public ExpectDamageShareStep(int players, string[] kinds, string folder, string[] refused = null)
        {
            _players = players; _kinds = kinds; _folder = folder; _refused = refused ?? new string[0];
        }

        public string Description => $"expect the recorded damage divided as for {_players} players ({string.Join(", ", _kinds)})";
        public void Start() { }

        public StepResult Poll()
        {
            var factor = new LogarithmicCurve(1).Factor(_players);
            var share = new DamageShare();
            var rows = new List<string>();
            var wrong = 0;
            foreach (var entry in DamageLedger.Entries)
            {
                var expected = share.Apply(entry.Raw, factor);
                // A share that empties the health is cut at zero, and some bosses refill it at once, such as an armour
                // that stuns and recovers; neither tells anything about the division.
                var matches = entry.Lost == expected || expected >= entry.Before;
                if (!matches) wrong++;
                // Only extra damage may reach an invincible enemy; a nail or a spell there means the shell let it in.
                var shell = entry.Invincible && entry.Kind != "extra";
                if (shell) wrong++;
                rows.Add(string.Join("\t", entry.Time.ToString("0.00", CultureInfo.InvariantCulture), entry.Source, entry.Kind, entry.Raw, expected, entry.Lost,
                    entry.Before, entry.After, entry.Invincible ? "invincible" : "open", shell ? "THROUGH SHELL" : matches ? "ok" : "WRONG"));
            }
            Directory.CreateDirectory(_folder);
            File.WriteAllLines(Path.Combine(_folder, "hits.tsv"), DamageLedger.Attempts);
            File.WriteAllLines(Path.Combine(_folder, "damage.tsv"), new[] { "time\tsource\tkind\traw\texpected\tlost\tbefore\tafter\tshell\tresult" }.Concat(rows));
            var summary = string.Join("; ", DamageLedger.Entries.GroupBy(entry => entry.Kind).Select(group =>
                $"{group.Key}: {group.Count()} hits, {group.Sum(entry => entry.Raw)} raw, {group.Sum(entry => entry.Lost)} lost"));
            var missing = _kinds.Where(kind => DamageLedger.Entries.All(entry => entry.Kind != kind)).ToList();
            var text = string.Format(CultureInfo.InvariantCulture, "factor {0:0.000}; {1}", factor, summary);
            if (missing.Count > 0) return StepResult.Failed($"no {string.Join(", ", missing)} damage recorded; {text}");
            var unrefused = _refused.Where(kind => !DamageLedger.Attempts.Any(row => row.Contains("\t" + kind + "\t") && row.Contains("\tinvincible\t") && row.EndsWith("refused"))).ToList();
            if (unrefused.Count > 0) return StepResult.Failed($"no {string.Join(", ", unrefused)} hit refused by the shell; {text}");
            return wrong == 0 ? StepResult.Succeeded(text) : StepResult.Failed($"{wrong} changes differ from the division; {text}");
        }
    }

    /// <summary>
    /// Swings the knight's own nail at an enemy a fixed number of times, placing the knight beside it for each swing.
    /// The swing and its hitbox are the game's; only the position is set, since a script cannot chase a boss on foot.
    /// </summary>
    public sealed class NailSwingsStep : IStep, IForcedStep
    {
        private const float Interval = 0.5f;
        private readonly string _enemy;
        private readonly int _count;
        private readonly bool _shut;
        private int _swings;
        private float _last;

        /// <param name="shut">Swing only while the enemy is invincible, to show those hits are refused.</param>
        public NailSwingsStep(string enemy, int count, bool shut = false) { _enemy = enemy; _count = count; _shut = shut; }
        public string Description => $"swing the nail at {_enemy} {_count} times while it is {(_shut ? "invincible" : "open to hits")}";

        public void Start()
        {
            var hero = HeroController.instance;
            hero.RegainControl();
            hero.StartAnimationControl();
            _last = Time.unscaledTime;
        }

        public StepResult Poll()
        {
            var enemy = EnemyObservation.Find(_enemy);
            if (enemy == null || !enemy.gameObject.activeInHierarchy) return StepResult.Waiting($"waiting for an active {_enemy}");
            var hero = HeroController.instance;
            Beside.Place(hero, enemy, 1.5f);
            // A boss in its introduction refuses every hit, which would say nothing about the division; the shut
            // swings want exactly that refusal, so each kind waits for its own moment.
            if (enemy.IsInvincible != _shut) return StepResult.Waiting($"{_enemy} invincible {enemy.IsInvincible}; {_swings} of {_count} swings");
            if (Time.unscaledTime - _last > Interval && !hero.cState.attacking)
            {
                if (_swings == _count) return StepResult.Succeeded($"{_swings} swings; {EnemyObservation.Describe(enemy)}");
                _last = Time.unscaledTime;
                _swings++;
                hero.Attack(GlobalEnums.AttackDirection.normal);
            }
            return StepResult.Waiting($"{_swings} of {_count} swings");
        }
    }

    /// <summary>
    /// Casts the knight's own spell at an enemy: the event the spell button sends reaches the knight's spell machine,
    /// which checks soul and the spell owned and shoots the game's projectile.
    /// </summary>
    public sealed class CastSpellStep : IStep, IForcedStep
    {
        private readonly string _enemy;
        private PlayMakerFSM _spells;
        private bool _cast;
        private float _since;
        private readonly List<string> _states = new List<string>();

        public CastSpellStep(string enemy) { _enemy = enemy; }
        public string Description => $"cast a spell at {_enemy}";

        public void Start()
        {
            var hero = HeroController.instance;
            if (PlayerData.instance.GetInt("fireballLevel") < 1) PlayerData.instance.SetInt("fireballLevel", 1);
            hero.AddMPCharge(99);
            hero.RegainControl();
            hero.StartAnimationControl();
            _spells = hero.gameObject.GetComponents<PlayMakerFSM>().FirstOrDefault(fsm => fsm.FsmName == "Spell Control");
            _since = Time.unscaledTime;
        }

        public StepResult Poll()
        {
            if (_spells == null) return StepResult.Failed("the knight has no spell machine");
            var enemy = EnemyObservation.Find(_enemy);
            if (enemy == null || !enemy.gameObject.activeInHierarchy) return StepResult.Waiting($"waiting for an active {_enemy}");
            var hero = HeroController.instance;
            if (_states.Count == 0 || _states[_states.Count - 1] != _spells.ActiveStateName) _states.Add(_spells.ActiveStateName);
            if (!_cast)
            {
                if (enemy.IsInvincible) return StepResult.Waiting($"{_enemy} is invincible");
                Beside.Place(hero, enemy, 5f);
                if (Time.unscaledTime - _since < 0.5f || _spells.ActiveStateName != "Inactive") return StepResult.Waiting($"spells in {_spells.ActiveStateName}");
                _cast = true;
                _since = Time.unscaledTime;
                _spells.SendEvent("QUICK CAST");
                return StepResult.Waiting("casting");
            }
            if (Time.unscaledTime - _since < 2f) return StepResult.Waiting($"spells in {_spells.ActiveStateName}");
            var path = string.Join(" > ", _states);
            return _states.Any(state => state.StartsWith("Fireball"))
                ? StepResult.Succeeded($"cast through {path}; {EnemyObservation.Describe(enemy)}")
                : StepResult.Failed($"no fireball was shot: {path}; MP {PlayerData.instance.GetInt("MPCharge")}");
        }
    }

    /// <summary>Keeps the knight beside an enemy for a while, so effects that follow the knight, such as charm clouds, reach it.</summary>
    public sealed class StayBesideStep : IStep, IForcedStep
    {
        private readonly string _enemy;
        private readonly float _seconds;
        private readonly float _gap;
        private float _since = -1f;

        /// <param name="gap">How far left of the body the knight stays; negative puts it over the body, for clouds too small to reach a floating boss.</param>
        public StayBesideStep(string enemy, float seconds, float gap = 1f) { _enemy = enemy; _seconds = seconds; _gap = gap; }
        public string Description => $"stay beside {_enemy} for {_seconds} s";
        public void Start() { }

        public StepResult Poll()
        {
            var enemy = EnemyObservation.Find(_enemy);
            if (enemy == null || !enemy.gameObject.activeInHierarchy) return StepResult.Waiting($"waiting for an active {_enemy}");
            if (_since < 0f) _since = Time.unscaledTime;
            Beside.Place(HeroController.instance, enemy, _gap);
            return Time.unscaledTime - _since < _seconds ? StepResult.Waiting("staying")
                : StepResult.Succeeded(EnemyObservation.Describe(enemy));
        }
    }

    /// <summary>
    /// Writes every frame, for a while, each collider of an enemy and whether it is invincible, for both the room's
    /// own object and HKMP's copy, so a handover shows which body parts each one had on either side of it.
    /// </summary>
    public sealed class TraceCollidersStep : IStep
    {
        private readonly string _enemy;
        private readonly float _seconds;
        private readonly string _folder;
        private readonly List<string> _rows = new List<string>();
        private float _since = -1f;

        public TraceCollidersStep(string enemy, float seconds, string folder) { _enemy = enemy; _seconds = seconds; _folder = folder; }
        public string Description => $"trace the colliders of {_enemy} for {_seconds} s";
        public void Start() { }

        public StepResult Poll()
        {
            if (_since < 0f) _since = Time.unscaledTime;
            foreach (var health in Resources.FindObjectsOfTypeAll<HealthManager>()
                         .Where(health => health.gameObject.scene.IsValid() && (health.name == _enemy || health.name == _enemy + "(Clone)")))
            {
                var parts = string.Join(" ", health.GetComponentsInChildren<Collider2D>(true)
                    .Select(collider => $"{collider.GetType().Name}:{(collider.enabled ? "on" : "off")}{(collider.isTrigger ? "/trigger" : "")}"));
                _rows.Add(string.Format(CultureInfo.InvariantCulture, "{0:0.00}\t{1}\t{2}\tactive {3}\tinvincible {4}\thost {5}\t{6}",
                    Time.unscaledTime, health.name, health.transform.position, health.gameObject.activeInHierarchy, health.IsInvincible,
                    StartReport.SceneHost, parts));
            }
            if (Time.unscaledTime - _since < _seconds) return StepResult.Waiting($"{_rows.Count} rows");
            Directory.CreateDirectory(_folder);
            File.WriteAllLines(Path.Combine(_folder, "colliders.tsv"), _rows);
            return StepResult.Succeeded($"{_rows.Count} rows");
        }
    }

    /// <summary>
    /// Writes every frame, for a while, whether each named object is active and drawn and which clip it plays, in
    /// the room's object and in HKMP's copy, so two games can be compared on what each player sees. Each row carries
    /// the wall clock, which lines the rows up with a screen recording.
    /// </summary>
    public sealed class TraceDrawingStep : IStep
    {
        private readonly string[] _names;
        private readonly float _seconds;
        private readonly string _folder;
        private readonly List<string> _rows = new List<string>();
        private float _since = -1f;

        public TraceDrawingStep(string[] names, float seconds, string folder) { _names = names; _seconds = seconds; _folder = folder; }
        public string Description => $"trace how {string.Join(", ", _names)} are drawn for {_seconds} s";
        public void Start() { }

        public StepResult Poll()
        {
            if (_since < 0f) _since = Time.unscaledTime;
            var clock = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);
            foreach (var body in Resources.FindObjectsOfTypeAll<GameObject>()
                         .Where(body => body.scene.IsValid() && _names.Any(name => body.name == name || body.name == name + "(Clone)")))
            {
                var renderer = body.GetComponent<Renderer>();
                var clip = body.GetComponent<tk2dSpriteAnimator>()?.CurrentClip?.name ?? "-";
                _rows.Add(string.Join("\t", clock, body.name, body.activeInHierarchy ? "active" : "inactive",
                    renderer == null ? "no renderer" : renderer.enabled ? "drawn" : "hidden", clip,
                    string.Format(CultureInfo.InvariantCulture, "{0:0.0},{1:0.0}", body.transform.position.x, body.transform.position.y),
                    StartReport.SceneHost ? "host" : "guest"));
            }
            if (Time.unscaledTime - _since < _seconds) return StepResult.Waiting($"{_rows.Count} rows");
            Directory.CreateDirectory(_folder);
            File.WriteAllLines(Path.Combine(_folder, "drawing.tsv"), _rows);
            return StepResult.Succeeded($"{_rows.Count} rows");
        }
    }

    internal static class Beside
    {
        /// <summary>Holds the knight left of the enemy's body, facing it, without gravity pulling it away.</summary>
        internal static void Place(HeroController hero, HealthManager enemy, float gap)
        {
            var body = enemy.GetComponentsInChildren<Collider2D>().FirstOrDefault(collider => collider.enabled && !collider.isTrigger)
                ?? enemy.GetComponentsInChildren<Collider2D>().FirstOrDefault(collider => collider.enabled);
            var centre = body != null ? body.bounds.center : enemy.transform.position;
            var half = body != null ? body.bounds.extents.x : 0f;
            hero.AffectedByGravity(false);
            hero.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
            hero.transform.position = new Vector3(centre.x - half - gap, centre.y, hero.transform.position.z);
            hero.FaceRight();
        }
    }
}
