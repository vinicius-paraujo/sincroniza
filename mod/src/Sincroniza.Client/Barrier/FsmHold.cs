using System;
using System.Linq;
using HutongGames.PlayMaker;

namespace Sincroniza.Client.Barrier {
    /// <summary>
    /// Holds one transition of a game state machine. The transition is redirected to a waiting state,
    /// so the fight does not begin; from there the hold either releases to the original target or
    /// returns to the state the transition left.
    /// </summary>
    public sealed class FsmHold {
        private const string WaitStatePrefix = "Sincroniza Wait ";
        private static readonly FsmEvent ReleaseEvent = FsmEvent.GetFsmEvent("SINCRONIZA RELEASE");
        private static readonly FsmEvent RearmEvent = FsmEvent.GetFsmEvent("SINCRONIZA REARM");

        private readonly PlayMakerFSM _fsm;
        private readonly FsmState _waitState;

        private FsmHold(PlayMakerFSM fsm, FsmState waitState) {
            _fsm = fsm;
            _waitState = waitState;
        }

        public bool IsHeld => _fsm != null && _fsm.ActiveStateName == _waitState.Name;

        /// <summary>Whether the state is one this hold put in front of a start, which the fight has not passed.</summary>
        internal static bool IsWaitState(string state) => state != null && state.StartsWith(WaitStatePrefix);

        internal static bool IsControlEvent(FsmEvent evt) => evt == ReleaseEvent || evt == RearmEvent;

        /// <summary>
        /// Redirects the transition leaving <paramref name="fromState"/> through <paramref name="eventName"/>.
        /// Returns null when the state machine does not have that transition.
        /// </summary>
        public static FsmHold Install(PlayMakerFSM fsm, string fromState, string eventName, Action reached, string rearmState = null) {
            var state = fsm.Fsm.GetState(fromState);
            var transition = state?.Transitions.FirstOrDefault(t => t.EventName == eventName);
            if (transition == null) {
                return null;
            }

            var target = transition.ToFsmState ?? fsm.Fsm.GetState(transition.ToState);
            var rearm = fsm.Fsm.GetState(rearmState ?? fromState);
            if (rearm == null) return null;
            var name = WaitStatePrefix + fromState + " " + eventName;
            var existing = fsm.Fsm.GetState(name);
            if (existing != null) {
                // A clone must report its own arrival, never call a delegate copied from the original body.
                existing.Actions = new FsmStateAction[] { new ReachedAction(reached) };
                return new FsmHold(fsm, existing);
            }
            var wait = new FsmState(fsm.Fsm) {
                Name = name,
                Actions = new FsmStateAction[] { new ReachedAction(reached) },
                Transitions = new[] {
                    new FsmTransition { FsmEvent = ReleaseEvent, ToState = target.Name, ToFsmState = target },
                    new FsmTransition { FsmEvent = RearmEvent, ToState = rearm.Name, ToFsmState = rearm },
                },
            };

            fsm.Fsm.States = fsm.Fsm.States.Concat(new[] { wait }).ToArray();
            transition.ToState = wait.Name;
            transition.ToFsmState = wait;
            return new FsmHold(fsm, wait);
        }

        /// <summary>Lets the held transition continue, so the fight begins.</summary>
        public void Release() {
            if (IsHeld) {
                _fsm.Fsm.Event(ReleaseEvent);
            }
        }

        /// <summary>Returns to the state the transition left, so reaching the start again holds again.</summary>
        public void Rearm() {
            if (IsHeld) {
                _fsm.Fsm.Event(RearmEvent);
            }
        }

        /// <summary>Reports that the game tried to begin the fight, then keeps the state machine waiting.</summary>
        private sealed class ReachedAction : FsmStateAction {
            private readonly Action _reached;

            public ReachedAction(Action reached) {
                _reached = reached;
            }

            public override void OnEnter() => _reached();
        }
    }
}
