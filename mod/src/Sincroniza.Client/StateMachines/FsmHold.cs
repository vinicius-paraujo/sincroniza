using System;
using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;

namespace Sincroniza.Client.StateMachines
{
    /// <summary>
    /// Holds one transition of a game state machine. The transition is redirected to a waiting state,
    /// so the fight does not begin; from there the hold either releases to the original target or
    /// returns to the state the transition left.
    /// </summary>
    public sealed class FsmHold
    {
        private const string WaitStatePrefix = "Sincroniza Wait ";
        private static readonly FsmEvent ReleaseEvent = FsmEvent.GetFsmEvent("SINCRONIZA RELEASE");
        private static readonly FsmEvent RearmEvent = FsmEvent.GetFsmEvent("SINCRONIZA REARM");

        private readonly PlayMakerFSM _fsm;
        private readonly FsmState _waitState;

        private readonly string _earlyEnd;

        private FsmHold(PlayMakerFSM fsm, FsmState waitState, string earlyEnd)
        {
            _fsm = fsm;
            _waitState = waitState;
            _earlyEnd = earlyEnd;
        }

        /// <summary>The state the held transition leads to once released.</summary>
        public string Target => _waitState.Transitions.FirstOrDefault(t => t.FsmEvent == ReleaseEvent)?.ToState;

        public bool IsHeld => _fsm != null && _fsm.ActiveStateName == _waitState.Name;

        /// <summary>Whether the state is one this hold put in front of a start, which the fight has not passed.</summary>
        internal static bool IsWaitState(string state) => state != null && state.StartsWith(WaitStatePrefix);

        internal static bool IsControlEvent(FsmEvent evt) => evt == ReleaseEvent || evt == RearmEvent;

        /// <summary>
        /// Redirects the transition leaving <paramref name="fromState"/> through <paramref name="eventName"/>.
        /// Returns null when the state machine does not have that transition.
        /// </summary>
        public static FsmHold Install(PlayMakerFSM fsm, string fromState, string eventName, Action reached, string rearmState = null,
            string earlyEnd = null)
        {
            var state = fsm.Fsm.GetState(fromState);
            var transition = state?.Transitions.FirstOrDefault(t => t.EventName == eventName);
            if (transition == null)
            {
                return null;
            }

            var target = transition.ToFsmState ?? fsm.Fsm.GetState(transition.ToState);
            var rearm = fsm.Fsm.GetState(rearmState ?? fromState);
            if (rearm == null) return null;
            var name = WaitStatePrefix + fromState + " " + eventName;
            var existing = fsm.Fsm.GetState(name);
            if (existing != null)
            {
                // A clone must report its own arrival, never call a delegate copied from the original body.
                existing.Actions = new FsmStateAction[] { new ReachedAction(reached) };
                return new FsmHold(fsm, existing, EarlyEndOf(existing, earlyEnd));
            }
            var transitions = new List<FsmTransition> {
                new FsmTransition { FsmEvent = ReleaseEvent, ToState = target.Name, ToFsmState = target },
                new FsmTransition { FsmEvent = RearmEvent, ToState = rearm.Name, ToFsmState = rearm },
            };
            // The native way out of the start that ends the encounter stays open while held.
            var early = earlyEnd == null ? null : state.Transitions.FirstOrDefault(t => t.EventName == earlyEnd);
            if (early != null)
            {
                var to = early.ToFsmState ?? fsm.Fsm.GetState(early.ToState);
                transitions.Add(new FsmTransition { FsmEvent = early.FsmEvent ?? FsmEvent.GetFsmEvent(earlyEnd), ToState = to.Name, ToFsmState = to });
            }
            var wait = new FsmState(fsm.Fsm)
            {
                Name = name,
                Actions = new FsmStateAction[] { new ReachedAction(reached) },
                Transitions = transitions.ToArray(),
            };

            fsm.Fsm.States = fsm.Fsm.States.Concat(new[] { wait }).ToArray();
            transition.ToState = wait.Name;
            transition.ToFsmState = wait;
            return new FsmHold(fsm, wait, early != null ? earlyEnd : null);
        }

        private static string EarlyEndOf(FsmState wait, string earlyEnd) =>
            earlyEnd != null && wait.Transitions.Any(t => t.EventName == earlyEnd) ? earlyEnd : null;

        /// <summary>Whether this event ends the encounter from the held start, so it must reach the game.</summary>
        public bool EndsEarly(FsmEvent evt) => _earlyEnd != null && evt != null && evt.Name == _earlyEnd;

        /// <summary>Lets the held transition continue, so the fight begins.</summary>
        public void Release()
        {
            if (IsHeld)
            {
                _fsm.Fsm.Event(ReleaseEvent);
            }
        }

        /// <summary>Returns to the state the transition left, so reaching the start again holds again.</summary>
        public void Rearm()
        {
            if (IsHeld)
            {
                _fsm.Fsm.Event(RearmEvent);
            }
        }

        /// <summary>Reports that the game tried to begin the fight, then keeps the state machine waiting.</summary>
        private sealed class ReachedAction : FsmStateAction
        {
            private readonly Action _reached;

            public ReachedAction(Action reached)
            {
                _reached = reached;
            }

            public override void OnEnter() => _reached();
        }
    }
}
