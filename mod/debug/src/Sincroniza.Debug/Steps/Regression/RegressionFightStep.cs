using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Bosses;
using Sincroniza.Client.Spectating;
using Sincroniza.Protocol;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Fights an active fight to its end the way a player would: native nail swings with the save's own nail damage,
/// only at enemies a player could reach, meaning inside the room, with a live collider and no wall between the knight
/// and the enemy. Nothing is killed by its health and no damage is raised, so every boss goes through its attacks
/// and phases before it dies on the game's own path. Only the scene host swings; the other copy follows the fight.
/// The step succeeds once the fight has ended and, on a copy that hosted the fight, the boss states were recorded;
/// on the other copy the bosses are replicas driven by the host, whose own state machines do not run.
/// </summary>
public sealed class RegressionFightStep : IStep, IForcedStep
{
    private const float Gap = 0.5f;
    private const float Interval = 0.45f;
    // Swings without damage before an enemy is left alone for a while, as one in an untouchable phase.
    private const int MissLimit = 12;
    private const float RestSeconds = 4f;
    private readonly string _fight, _folder;
    private readonly string[] _bosses;
    private readonly float _limit;
    private readonly Dictionary<HealthManager, float> _resting = new Dictionary<HealthManager, float>();
    private readonly HashSet<string> _struck = new HashSet<string>();
    private readonly FightPickups _pickups;
    private HealthManager _target;
    // Where the knight may stand while fighting: between the arena's gates, or the room for a fight without them.
    private Rect _ground;
    private bool _hosted;
    private string _lastRefusals = "";
    private int _lastHp, _misses, _swings, _hits;
    private float _started, _lastSwing, _inactiveSince = -1f;

    /// <param name="bosses">The fight's bosses. While one is alive only they are struck, so the room's common
    /// enemies never lead the knight away; the others are struck once no boss is left, such as young an arena counts.</param>
    /// <param name="pickups">Objects the fight waits for the knight to take, touched while nothing can be struck.</param>
    public RegressionFightStep(string fight, string folder, float limit, string[] bosses, string[] pickups)
    {
        _fight = fight; _folder = folder; _limit = limit; _bosses = bosses ?? new string[0];
        _pickups = new FightPickups(pickups);
    }

    public string Description => $"fight {_fight} to its end with native nail swings at reachable enemies";

    public void Start()
    {
        _started = Time.realtimeSinceStartup;
        HeroController hero = HeroController.instance;
        // The slash hitbox comes from the hero's animation, which needs control back after the teleport.
        hero.RegainControl();
        hero.StartAnimationControl();
        _ground = Ground(_fight);
    }

    // A player is shut in between the arena's gates; standing beyond them, the knight would be placed out of the
    // room's view, where the camera shows only black, and its swings would land on the gates.
    // The gates bound the knight only sideways: a boss can break the arena's floor and fall below the gates,
    // where a player follows it to strike it again, so the whole height of the room stays open.
    private const float GateMargin = 1.5f;

    private static Rect Ground(string fight)
    {
        var room = new Rect(0f, 0f, GameManager.instance.sceneWidth, GameManager.instance.sceneHeight);
        Sincroniza.Core.Bosses.BossFight data = EmbeddedBossLoader.Load(new RetreatRecorderKey.ModLog()).All.FirstOrDefault(f => f.Id == fight);
        Rect? area = data?.WaitGate == null ? null : WaitGate.Area(data.WaitGate);
        if (area == null) return room;
        Rect a = area.Value;
        return new Rect(a.xMin + GateMargin, room.yMin, a.width - 2f * GateMargin, room.height);
    }

    public StepResult Poll()
    {
        float elapsed = Time.realtimeSinceStartup - _started;
        FightStatePacket state = Object.FindObjectOfType<SpectatorClient>()?.Fight;
        bool active = state?.FightId == _fight && state.Active;
        if (!active)
        {
            if (_inactiveSince < 0f) _inactiveSince = Time.realtimeSinceStartup;
            HeroController.instance.AffectedByGravity(true);
            return Time.realtimeSinceStartup - _inactiveSince < 1f ? StepResult.Waiting("fight ending") : Ended(elapsed);
        }
        _inactiveSince = -1f;
        if (elapsed > _limit) return StepResult.Failed($"{_fight} still active after {_limit:F0} s; {Summary()}");
        if (HkmpMenu.Find()?.ClientManager?.IsSceneHost != true) return StepResult.Waiting($"following the fight, {elapsed:F0} s");
        _hosted = true;
        Swing();
        return StepResult.Waiting($"{elapsed:F0} s, {Summary()}");
    }

    private void Swing()
    {
        HeroController hero = HeroController.instance;
        if (_target == null || _target.isDead || !_target.gameObject.activeInHierarchy || Spot(_target) == null)
        {
            _target = Choose(hero);
            _misses = 0;
            _lastHp = _target == null ? 0 : _target.hp;
        }
        if (_target == null)
        {
            // Nothing a player could hit now, such as a boss between phases: the knight takes what the fight
            // waits for, or else waits on the floor.
            hero.AffectedByGravity(true);
            _pickups.TouchNext(hero);
            return;
        }
        if (_target.hp < _lastHp) { _misses = 0; _hits++; _struck.Add(_target.name); }
        _lastHp = _target.hp;
        Vector3 spot = Spot(_target).Value;
        hero.AffectedByGravity(false);
        hero.transform.position = spot;
        hero.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
        Bounds bounds = Body(_target).bounds;
        bool below = spot.y < bounds.min.y;
        if (spot.x < bounds.center.x) hero.FaceRight(); else if (spot.x > bounds.center.x) hero.FaceLeft();
        if (Time.unscaledTime - _lastSwing < Interval || hero.cState.attacking) return;
        _lastSwing = Time.unscaledTime;
        _swings++;
        if (++_misses > MissLimit)
        {
            _resting[_target] = Time.unscaledTime + RestSeconds;
            _target = null;
            return;
        }
        // From below, as a player reaching a flying enemy does, the swing goes up.
        hero.Attack(below ? GlobalEnums.AttackDirection.upward : GlobalEnums.AttackDirection.normal);
    }

    // The nearest enemy a player could reach and that is not resting after swings that did nothing. Each enemy
    // left out is written with the reason, so a fight that is never struck shows which rule refused its boss.
    private HealthManager Choose(HeroController hero)
    {
        Vector3 at = hero.transform.position;
        var refusals = new List<string>();
        HealthManager chosen = null;
        HealthManager[] live = Object.FindObjectsOfType<HealthManager>()
            .Where(enemy => enemy.gameObject.activeInHierarchy && !enemy.isDead && enemy.hp > 0).ToArray();
        HealthManager[] bosses = live.Where(IsBoss).ToArray();
        foreach (HealthManager enemy in (bosses.Length > 0 ? bosses : live)
                     .OrderBy(enemy => (enemy.transform.position - at).sqrMagnitude))
        {
            string why = enemy.IsInvincible ? "invincible"
                : _resting.TryGetValue(enemy, out float until) && Time.unscaledTime <= until ? "resting after misses"
                : Refusal(enemy);
            if (why == null) { chosen = enemy; break; }
            refusals.Add($"{enemy.name} at {(Vector2)enemy.transform.position}: {why}");
        }
        string line = string.Join("; ", refusals);
        if (line != _lastRefusals)
        {
            _lastRefusals = line;
            File.AppendAllText(Path.Combine(_folder, "fight.txt"), $"{System.DateTime.Now:HH:mm:ss.fff}	chose {(chosen == null ? "none" : chosen.name)}	refused {line}{System.Environment.NewLine}");
        }
        return chosen;
    }

    private bool IsBoss(HealthManager enemy)
    {
        string name = enemy.name.EndsWith("(Clone)") ? enemy.name.Substring(0, enemy.name.Length - "(Clone)".Length) : enemy.name;
        return _bosses.Contains(name);
    }

    private static Collider2D Body(HealthManager enemy) =>
        enemy.GetComponentsInChildren<Collider2D>().FirstOrDefault(collider => collider.enabled && !collider.isTrigger)
        ?? enemy.GetComponentsInChildren<Collider2D>().FirstOrDefault(collider => collider.enabled);

    // The room's own size, which its camera keeps to: an enemy beyond it is somewhere no player can go.
    private static bool InsideRoom(Vector2 point) => point.x >= 0f && point.y >= 0f
        && point.x <= GameManager.instance.sceneWidth && point.y <= GameManager.instance.sceneHeight;

    /// <summary>Why a player could not reach the enemy now, or null when it can.</summary>
    private string Refusal(HealthManager enemy)
    {
        // The game turns an enemy's own collider off while it cannot be hit, such as a zombie still buried; its
        // children keep their range triggers on, which would otherwise pass for a body to strike.
        Collider2D own = enemy.GetComponent<Collider2D>();
        if (own != null && !own.enabled) return "its own collider is off";
        Collider2D body = Body(enemy);
        if (body == null) return "no live collider";
        if (!InsideRoom(body.bounds.center)) return $"outside the room at {(Vector2)body.bounds.center}";
        return Spot(enemy) == null ? "no spot inside the fight's ground, free of walls, to strike it from" : null;
    }

    /// <summary>
    /// A spot a player could swing from: beside the enemy, nearer side first, or under it for an upward swing,
    /// inside the fight's ground, free of the room's walls and with no wall between it and the enemy. Null when there is none or the enemy
    /// cannot be struck.
    /// </summary>
    private Vector3? Spot(HealthManager enemy)
    {
        Collider2D body = Body(enemy);
        if (body == null || !InsideRoom(body.bounds.center)) return null;
        HeroController hero = HeroController.instance;
        Vector2 size = hero.GetComponent<Collider2D>().bounds.size;
        int terrain = LayerMask.GetMask("Terrain");
        Bounds bounds = body.bounds;
        float near = hero.transform.position.x <= bounds.center.x ? -1f : 1f;
        Vector2[] spots =
        {
            new Vector2(bounds.center.x + near * (bounds.extents.x + Gap), bounds.center.y),
            new Vector2(bounds.center.x - near * (bounds.extents.x + Gap), bounds.center.y),
            new Vector2(bounds.center.x, bounds.min.y - size.y / 2f - Gap),
        };
        foreach (Vector2 spot in spots)
        {
            if (!_ground.Contains(spot)) continue;
            if (Physics2D.OverlapBox(spot, size, 0f, terrain) != null) continue;
            if (Physics2D.Linecast(spot, bounds.center, terrain).collider != null) continue;
            return new Vector3(spot.x, spot.y, hero.transform.position.z);
        }
        return null;
    }

    private StepResult Ended(float elapsed)
    {
        string events = Path.Combine(_folder, "events.txt");
        int states = File.Exists(events) ? File.ReadAllLines(events).Count(line => line.Contains("\tstate\t")) : 0;
        if (states == 0 && _hosted) return StepResult.Failed($"{_fight} ended after {elapsed:F1} s, but no boss state was recorded");
        return StepResult.Succeeded($"{_fight} ended after {elapsed:F1} s; {states} boss states recorded{(_hosted ? "" : " on this copy, which never hosted")}; {Summary()}");
    }

    private string Summary() => $"{_swings} swings, {_hits} hits on {(_struck.Count == 0 ? "nothing" : string.Join(", ", _struck))}";
}
