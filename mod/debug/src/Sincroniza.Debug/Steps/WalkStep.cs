using System;
using System.Linq;
using System.Reflection;
using MonoMod.RuntimeDetour;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps {
    /// <summary>
    /// Walks with the game's own movement, to the right, to the left or towards the other player, until the
    /// barrier holds the knight or the time runs out. Nothing is moved directly, so triggers react as in play.
    /// </summary>
    public sealed class WalkStep : IStep {
        private readonly string _direction;
        private readonly float _seconds;
        private Hook _move;
        private float _started;

        public WalkStep(string direction, float seconds) { _direction = direction; _seconds = seconds; }

        public string Description => $"walk {_direction} until the wait holds the knight";

        public void Start() {
            _started = Time.unscaledTime;
            _move = new Hook(typeof(HeroController).GetMethod("Move", BindingFlags.Instance | BindingFlags.NonPublic),
                (Action<Action<HeroController, float>, HeroController, float>) ((original, knight, direction) =>
                    original(knight, _move == null ? direction : Direction(knight))));
        }

        private float Direction(HeroController knight) {
            if (_direction == "right") return 1f;
            if (_direction == "left") return -1f;
            var peer = HkmpMenu.Find().ClientManager.Players.FirstOrDefault(p => p.IsInLocalScene)?.PlayerObject;
            return peer == null ? 0f : Mathf.Sign(peer.transform.position.x - knight.transform.position.x);
        }

        public StepResult Poll() {
            var hero = HeroController.instance;
            if (hero == null) return StepResult.Waiting("waiting for the knight");
            var position = (Vector2) hero.transform.position;
            if (BarrierProbe.Client.WaitingAt != null) return Stop(StepResult.Succeeded($"held at {position}"));
            if (Time.unscaledTime - _started > _seconds) return Stop(StepResult.Failed($"never held; knight at {position}"));
            return StepResult.Waiting($"walking, at {position}");
        }

        private StepResult Stop(StepResult result) {
            _move?.Dispose();
            _move = null;
            return result;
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
