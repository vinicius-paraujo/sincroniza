using System.Linq;
using Sincroniza.Core.Benches;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps {
    internal static class Bench {
        public static PlayMakerFSM Fsm() => Object.FindObjectsOfType<PlayMakerFSM>()
            .FirstOrDefault(fsm => fsm.FsmName == "Bench Control" && fsm.Fsm.GetState("Start Rest") != null);
    }

    // Stands the knight beside the bench and starts the game's own "sit" flow, as pressing up there would.
    public sealed class SitOnBenchStep : IStep {
        private readonly float _offset;
        private bool _placed;
        private float _since;

        public SitOnBenchStep(float offset) {
            _offset = offset;
        }

        public string Description => $"sit on the bench from {_offset} units away";

        public void Start() { }

        public StepResult Poll() {
            var bench = Bench.Fsm();
            var hero = HeroController.instance;
            if (bench == null || hero == null) return StepResult.Waiting("waiting for the bench");

            if (!_placed) {
                var position = hero.transform.position;
                hero.transform.position = new Vector3(bench.transform.position.x + _offset, position.y + 0.3f, position.z);
                hero.GetComponent<Rigidbody2D>().isKinematic = false;
                hero.AffectedByGravity(true);
                hero.StartAnimationControl();
                hero.RegainControl();
                _placed = true;
                _since = Time.time;
                return StepResult.Waiting("landing");
            }

            if (Time.time - _since < 0.6f || !hero.cState.onGround) return StepResult.Waiting("landing");
            bench.SetState("Hide Prompt");
            return StepResult.Succeeded($"sitting from x {hero.transform.position.x}, bench at {bench.transform.position.x}");
        }
    }

    public sealed class GetUpStep : IStep {
        public string Description => "get up from the bench";

        public void Start() { }

        public StepResult Poll() {
            var bench = Bench.Fsm();
            if (bench == null || bench.ActiveStateName != "Resting") return StepResult.Waiting($"bench in {bench?.ActiveStateName}");
            bench.SendEvent("GET UP");
            return StepResult.Succeeded();
        }
    }

    // Waits until the knight sits in the given seat: at the bench, at the seat's offset from the centre.
    public sealed class ExpectSeatStep : IStep {
        private const float Tolerance = 0.2f;
        private readonly int _seat;

        public ExpectSeatStep(int seat) {
            _seat = seat;
        }

        public string Description => $"expect to sit in seat {_seat}";

        public void Start() { }

        public StepResult Poll() {
            var bench = Bench.Fsm();
            var hero = HeroController.instance;
            if (bench == null || hero == null) return StepResult.Waiting("waiting for the bench");

            var offset = hero.transform.position.x - bench.transform.position.x;
            var expected = BenchSeats.Offset(_seat);
            var state = $"offset {offset:0.00}, expected {expected:0.00}, at bench {PlayerData.instance.atBench}, bench state {bench.ActiveStateName}";
            return PlayerData.instance.atBench && bench.ActiveStateName == "Resting" && Mathf.Abs(offset - expected) <= Tolerance
                ? StepResult.Succeeded(state)
                : StepResult.Waiting(state);
        }
    }
}
