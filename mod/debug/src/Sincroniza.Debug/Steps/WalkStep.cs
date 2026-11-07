using System;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps {
    /// <summary>
    /// Walks with the game's own movement, to the right, to the left, towards the other player or up to an
    /// object ("to:Name"), until the barrier holds the knight, the object is in reach, or the time runs out. Nothing is moved directly, so triggers react as in play; small obstacles are
    /// cleared with the game's own jump.
    /// </summary>
    public sealed class WalkStep : IStep {
        private readonly string _direction;
        private readonly float _seconds;
        // Keeps walking for the whole time even while the knight waits, as a player moving behind the gates would.
        private readonly bool _through;
        private VirtualPad _pad;
        private float _started;

        public WalkStep(string direction, float seconds, bool through = false) { _direction = direction; _seconds = seconds; _through = through; }

        private const float Reach = 1.6f;

        public string Description => _through ? $"walk {_direction} for {_seconds} s" : $"walk {_direction} until the wait holds the knight";

        private Transform Target => _direction.StartsWith("to:")
            ? BarrierProbe.Boss(_direction.Substring(3))?.transform
            : _direction == "right" || _direction == "left" ? null
            : HkmpMenu.Find().ClientManager.Players.FirstOrDefault(p => p.IsInLocalScene)?.PlayerObject?.transform;

        public void Start() {
            _started = Time.unscaledTime;
            _pad = new VirtualPad(Direction);
        }

        private float Direction(HeroController knight) {
            if (_direction == "right") return 1f;
            if (_direction == "left") return -1f;
            var target = Target;
            return target == null || Mathf.Abs(target.position.x - knight.transform.position.x) <= Reach ? 0f
                : Mathf.Sign(target.position.x - knight.transform.position.x);
        }

        public StepResult Poll() {
            var hero = HeroController.instance;
            if (hero == null) return StepResult.Waiting("waiting for the knight");
            var position = (Vector2) hero.transform.position;
            _pad?.Update(hero);
            if (_through) return Time.unscaledTime - _started > _seconds
                ? Stop(StepResult.Succeeded($"walked to {position}, waiting at {BarrierProbe.Client.WaitingAt ?? "nothing"}"))
                : StepResult.Waiting($"walking, at {position}");
            if (BarrierProbe.Client.WaitingAt != null) return Stop(StepResult.Succeeded($"held at {position}"));
            if (Target != null && Mathf.Abs(Target.position.x - position.x) <= Reach)
                return Stop(StepResult.Succeeded("reached " + _direction.Replace("to:", "") + $" at {position}"));
            if (Time.unscaledTime - _started > _seconds) return Stop(StepResult.Failed($"never held; knight at {position}"));
            return StepResult.Waiting($"walking, at {position}");
        }

        private StepResult Stop(StepResult result) {
            _pad?.Dispose();
            _pad = null;
            return result;
        }
    }

    /// <summary>Checks which fight the local knight waits for; no fight means it does not wait.</summary>
    /// <summary>Fails unless the knight stands within a distance of a point on both axes, such as where a recorded way out ends.</summary>
    public sealed class ExpectHeroNearStep : IStep {
        private readonly Vector2 _point;
        private readonly float _tolerance;
        public ExpectHeroNearStep(float x, float y, float tolerance) { _point = new Vector2(x, y); _tolerance = tolerance; }
        public string Description => $"expect the knight within {_tolerance} of {_point}";
        public void Start() { }
        public StepResult Poll() {
            var at = (Vector2) HeroController.instance.transform.position;
            var detail = $"knight at {at}";
            return Mathf.Abs(at.x - _point.x) <= _tolerance && Mathf.Abs(at.y - _point.y) <= _tolerance
                ? StepResult.Succeeded(detail) : StepResult.Failed(detail);
        }
    }

    /// <summary>Opens the way-out recorder and succeeds once the developer closes it after the last one.</summary>
    public sealed class RecordWaysOutStep : IStep {
        private readonly string _plan;
        private readonly string _copy;
        private readonly string _role;
        private readonly bool _playNormally;
        public RecordWaysOutStep(string plan, string copy = null, string role = null, bool playNormally = false) {
            _plan = plan; _copy = copy; _role = role; _playNormally = playNormally;
        }
        public string Description => _plan == null ? "record the ways out of the arenas" : $"record the ways out in {_plan}";
        public void Start() => RetreatRecorderKey.Open(_plan, _copy, _role, _playNormally);
        public StepResult Poll() => RetreatRecorderKey.Closed ? StepResult.Succeeded("recorder closed") : StepResult.Waiting("recording");
    }

    public sealed class ExpectWaitingAtStep : IStep {
        private readonly string _fight;
        public ExpectWaitingAtStep(string fight) { _fight = string.IsNullOrEmpty(fight) ? null : fight; }
        public string Description => _fight == null ? "expect the knight not to wait" : $"expect the knight to wait for {_fight}";
        public void Start() { }
        public StepResult Poll() {
            var waiting = BarrierProbe.Client.WaitingAt;
            var detail = $"waiting at {waiting ?? "nothing"}, knight at {(Vector2) HeroController.instance.transform.position}";
            return waiting == _fight ? StepResult.Succeeded(detail) : StepResult.Failed(detail);
        }
    }

    /// <summary>
    /// After the gates close, reports where the knight is relative to them and fails when a closed gate stands
    /// between the knight and the middle of the arena.
    /// </summary>
    public sealed class ExpectInsideGatesStep : IStep {
        public string Description => "expect the knight between the closed battle gates";
        public void Start() { }

        public StepResult Poll() {
            var hero = HeroController.instance;
            var gates = UnityEngine.Object.FindObjectsOfType<PlayMakerFSM>()
                .Where(machine => machine.gameObject.scene.name == Game.Scene && machine.FsmName == "BG Control")
                .Select(machine => machine.GetComponent<Collider2D>()).Where(collider => collider != null && collider.enabled).ToArray();
            if (hero == null || gates.Length < 2) return StepResult.Waiting($"waiting for closed gates ({gates.Length})");
            var x = hero.transform.position.x;
            var left = gates.Min(g => g.bounds.center.x);
            var right = gates.Max(g => g.bounds.center.x);
            var detail = $"knight at {(Vector2) hero.transform.position}; gates " +
                string.Join(", ", gates.Select(g => $"{g.name} {(Vector2) g.bounds.center}"));
            return x > left && x < right ? StepResult.Succeeded(detail) : StepResult.Failed("outside the gates: " + detail);
        }
    }
}
