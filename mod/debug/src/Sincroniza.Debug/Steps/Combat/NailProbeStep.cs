using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Strikes every living enemy of the room once with the knight's own nail and writes whether its health fell.
    /// A direct call to the health component is refused by bosses and arenas even before any handover, so only a
    /// real swing tells whether players can still hurt an enemy.
    /// </summary>
    public sealed class NailProbeStep : IStep, IForcedStep
    {
        private const float Settle = 0.8f, Watch = 1.2f;
        private readonly string _folder, _case, _phase;
        private Queue<HealthManager> _targets;
        private HealthManager _current;
        private int _before;
        private float _since;
        private bool _swung, _fromLeft, _wasInvincible;
        private Vector3 _start;
        private readonly List<string> _rows = new List<string>();
        private readonly List<string> _queued = new List<string>();

        public NailProbeStep(string folder, string caseName, string phase) { _folder = folder; _case = caseName; _phase = phase; }
        public string Description => $"strike every enemy with the nail {_phase} ({_case})";
        public void Start() { }

        public StepResult Poll()
        {
            if (!Game.InGame) return StepResult.Waiting(Game.Describe());
            var hero = HeroController.instance;
            if (_targets == null)
            {
                // The targets come from HKMP's own entity list, the same one the handover works on, so every enemy it
                // hands over is either struck or written down with the reason it could not be.
                _targets = new Queue<HealthManager>();
                foreach (var body in HandoverSnapshotStep.RunningBodies())
                {
                    var health = body.Value == null ? null : body.Value.GetComponent<HealthManager>();
                    if (health == null) { Record(null, $"SKIPPED {body.Key}: {(body.Value == null ? "no body" : body.Value.name + " has no health")}"); continue; }
                    var reason = !body.Value.activeInHierarchy ? "inactive" : health.isDead ? "dead" : health.hp <= 0 ? "no health"
                        : !health.enabled ? "health disabled" : Carried(body.Value) ? "carried by a summon" : null;
                    if (reason == null) { _targets.Enqueue(health); _queued.Add(body.Key + " " + health.name); }
                    else Record(health, $"SKIPPED {body.Key}: {reason}");
                }
                _start = hero.transform.position;
                _wasInvincible = PlayerData.instance.GetBool("isInvincible");
                PlayerData.instance.SetBool("isInvincible", true);
            }
            if (_current == null)
            {
                if (_targets.Count == 0) return Finish(hero);
                _current = _targets.Dequeue();
                _before = _current.hp; _since = Time.unscaledTime; _swung = false;
                hero.RelinquishControl();
                hero.AffectedByGravity(false);
                var body = hero.GetComponent<Rigidbody2D>();
                body.isKinematic = true; body.velocity = Vector2.zero;
                // Striking from the side of where the knight started keeps it inside the room; standing beyond an
                // enemy near a wall can put the knight in a doorway and carry it to the next room.
                if (_current != null)
                {
                    _fromLeft = _current.transform.position.x >= _start.x;
                    if (_fromLeft) hero.FaceRight(); else hero.FaceLeft();
                }
            }
            var enemy = _current;
            if (enemy == null || !enemy.gameObject.activeInHierarchy) { Record(enemy, "GONE"); _current = null; return Waiting(); }
            if (!_swung) hero.transform.position = enemy.transform.position + new Vector3(_fromLeft ? -1.5f : 1.5f, 0, 0);
            if (!_swung && Time.unscaledTime - _since > Settle)
            {
                _swung = true; _since = Time.unscaledTime; _before = enemy.hp;
                hero.RegainControl(); hero.StartAnimationControl();
                hero.Attack(GlobalEnums.AttackDirection.normal);
            }
            if (_swung && (enemy.hp < _before || Time.unscaledTime - _since > Watch))
            {
                Record(enemy, enemy.hp < _before ? $"hit {_before}->{enemy.hp}" : $"NO DAMAGE {_before}");
                _current = null;
            }
            return Waiting();
        }

        /// <summary>
        /// Whether the enemy still waits inside a summon that has not released it. It is already active but no
        /// player could reach it; killing it there leaves its wave waiting for an enemy that never arrives.
        /// </summary>
        internal static bool Carried(GameObject body)
        {
            for (var parent = body.transform.parent; parent != null; parent = parent.parent)
            {
                if (parent.GetComponents<PlayMakerFSM>().Any(fsm => fsm.FsmName == "summon")) return true;
            }

            return false;
        }

        private static bool InRoom(HealthManager enemy) =>
            enemy.gameObject.scene.name == Game.Scene || enemy.gameObject.scene.name == Game.Scene + "_boss";

        private StepResult Waiting() => StepResult.Waiting($"{_rows.Count} enemies struck");

        private void Record(HealthManager enemy, string outcome)
        {
            var name = enemy == null ? "destroyed" : enemy.name;
            var at = enemy == null ? Vector3.zero : enemy.transform.position;
            var invincible = enemy != null && enemy.IsInvincible ? "invincible" : "";
            _rows.Add(string.Join("\t", DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture), _case, _phase,
                StartReport.SceneHost ? "host" : "guest", name, string.Format(CultureInfo.InvariantCulture, "{0:0.0},{1:0.0}", at.x, at.y),
                invincible, outcome));
        }

        private StepResult Finish(HeroController hero)
        {
            hero.AffectedByGravity(true);
            hero.GetComponent<Rigidbody2D>().isKinematic = false;
            hero.RegainControl();
            hero.transform.position = _start;
            // A test that keeps the knight unhurt on its own must stay that way after the probe.
            PlayerData.instance.SetBool("isInvincible", _wasInvincible);
            Directory.CreateDirectory(_folder);
            File.AppendAllLines(Path.Combine(_folder, "nail.tsv"), _rows);
            var missed = _rows.Count(row => row.Contains("NO DAMAGE"));
            return StepResult.Succeeded($"{_rows.Count} rows, {missed} without damage; queued: {string.Join(", ", _queued)}");
        }
    }
}
