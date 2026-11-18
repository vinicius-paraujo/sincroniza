using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Samples a boss every frame and fails if it leaves the room. Room bounds are the scene size the game
    /// uses for its camera, so a boss beyond them is outside every wall the player can see.
    /// </summary>
    public sealed class TraceBossStep : IStep
    {
        private const float Margin = 2f;
        private readonly string _folder, _boss, _fsm;
        private readonly float _seconds;
        private float _started;
        private int _samples;
        private string _states = string.Empty;
        private Vector2 _min = Vector2.positiveInfinity, _max = Vector2.negativeInfinity;

        public TraceBossStep(string folder, string boss, string fsm, float seconds)
        {
            _folder = folder; _boss = boss; _fsm = fsm; _seconds = seconds;
        }

        public string Description => $"trace {_boss} for {_seconds:F0} s and keep it inside the room";
        public void Start() => Directory.CreateDirectory(_folder);

        // Every state machine on the boss with its state and its true flags, since helpers such as a climb run beside the main one.
        private static string Machines(GameObject boss) =>
            string.Join(" ", boss.GetComponents<PlayMakerFSM>().Select(fsm => fsm.FsmName + "=" + fsm.ActiveStateName
                + (fsm.enabled ? "" : "(off)") + string.Concat(fsm.FsmVariables.BoolVariables.Where(flag => flag.Value).Select(flag => "+" + flag.Name).ToArray())).ToArray());

        // Solid colliders just around the boss's body, so a boss that stops moving shows what it ran into.
        private static string Touching(Collider2D body)
        {
            if (body == null) return "";
            var bounds = body.bounds;
            var near = Physics2D.OverlapBoxAll(bounds.center, (Vector2)bounds.size + new Vector2(0.4f, 0.1f), 0f)
                .Where(other => other != null && !other.isTrigger && other.attachedRigidbody != body.attachedRigidbody);
            return string.Join(" ", near.Select(other => string.Format(CultureInfo.InvariantCulture, "{0}[{1}]@{2:F1}..{3:F1}",
                other.gameObject.name, LayerMask.LayerToName(other.gameObject.layer), other.bounds.min.x, other.bounds.max.x)).ToArray());
        }

        public StepResult Poll()
        {
            if (!Game.InGame) return StepResult.Waiting(Game.Describe());
            var boss = BarrierProbe.Boss(_boss);
            if (boss == null || !boss.gameObject.activeInHierarchy) return StepResult.Waiting("waiting for the active boss");
            if (_started == 0f) _started = Time.unscaledTime;
            var machine = BarrierProbe.Machine(_boss, _fsm);
            var position = (Vector2)boss.transform.position;
            var velocity = boss.GetComponent<Rigidbody2D>()?.velocity ?? Vector2.zero;
            var host = HkmpMenu.Find().ClientManager.IsSceneHost;
            var state = machine?.ActiveStateName;
            if (!_states.EndsWith(state ?? "", StringComparison.Ordinal)) _states += (_states.Length > 0 ? ">" : "") + state;
            _min = Vector2.Min(_min, position); _max = Vector2.Max(_max, position);
            File.AppendAllText(Path.Combine(_folder, "boss-trace.csv"), string.Format(CultureInfo.InvariantCulture,
                "{0:F3},{1},{2},{3:F2},{4:F2},{5:F2},{6:F2},{7},{8},{9}\n", Time.unscaledTime, _boss, state, position.x, position.y,
                velocity.x, velocity.y, host, boss.hp, Touching(boss.GetComponent<Collider2D>()) + " | " + Machines(boss.gameObject)));
            // Every copy of the boss, original and HKMP clone, with its physics; a handover swaps which one is active.
            var copies = UnityEngine.Object.FindObjectsOfType<HealthManager>(true)
                .Where(h => h.gameObject.name == _boss || h.gameObject.name == _boss + "(Clone)")
                .Select(h =>
                {
                    var body = h.GetComponent<Rigidbody2D>(); var area = h.GetComponent<Collider2D>();
                    return string.Format(CultureInfo.InvariantCulture, "{0}:{1}:{2:F1}:{3:F1}:k{4}:g{5:F1}:c{6}:fsm{7}",
                        h.gameObject.name, h.gameObject.activeInHierarchy ? "on" : "off", h.transform.position.x, h.transform.position.y,
                        body != null && body.isKinematic, body?.gravityScale ?? 0f, area != null && area.enabled,
                        h.GetComponents<PlayMakerFSM>().Any(f => f.FsmName == _fsm && f.enabled));
                });
            File.AppendAllText(Path.Combine(_folder, "boss-copies.csv"), string.Format(CultureInfo.InvariantCulture, "{0:F3},{1},{2}\n",
                Time.unscaledTime, host, string.Join(" ", copies)));
            _samples++;
            var width = GameManager.instance.sceneWidth; var height = GameManager.instance.sceneHeight;
            if (position.x < -Margin || position.y < -Margin || position.x > width + Margin || position.y > height + Margin)
                return StepResult.Failed($"left the room {width:F0}x{height:F0} at {position}, state {state}, velocity {velocity}, host {host}; states {_states}");
            return Time.unscaledTime - _started < _seconds ? StepResult.Waiting($"{_samples} samples, state {state}")
                : StepResult.Succeeded($"{_samples} samples inside {width:F0}x{height:F0}; x {_min.x:F1}..{_max.x:F1}, y {_min.y:F1}..{_max.y:F1}; states {_states}");
        }
    }
}
