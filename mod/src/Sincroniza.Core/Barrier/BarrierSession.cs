using System.Collections.Generic;

namespace Sincroniza.Core.Barrier {
    /// <summary>What the client should do in response to an event at a fight's start.</summary>
    public enum BarrierDecision {
        /// <summary>Nothing changes; a held start stays held.</summary>
        None,

        /// <summary>Freeze the knight, show the indicator and tell the server.</summary>
        Wait,

        /// <summary>Let the held start continue, so the fight begins.</summary>
        Release,

        /// <summary>Give the knight back to the player and tell the server; the start stays held.</summary>
        Leave,

        /// <summary>Return the held start to its original state, so reaching it again waits again.</summary>
        Rearm,
    }

    /// <summary>
    /// The client's side of the barrier for the local player: whether it is waiting, at which fight,
    /// and which fights it left without walking away from their start yet.
    /// </summary>
    public sealed class BarrierSession {
        private readonly HashSet<string> _left = new HashSet<string>();
        private readonly HashSet<string> _released = new HashSet<string>();

        /// <summary>The fight the local knight is waiting at, or null.</summary>
        public string WaitingAt { get; private set; }

        public bool IsWaiting => WaitingAt != null;

        /// <summary>The game tried to start a fight and the start is now held.</summary>
        /// <param name="connected">Without a server there is nobody to wait for.</param>
        public BarrierDecision StartReached(string fightId, bool connected) {
            // Several entrances or a recurring preparation state can reach the same encounter again.
            if (!connected || _released.Contains(fightId)) {
                return BarrierDecision.Release;
            }

            // A player who left stays free until it walks away; the start stays held meanwhile.
            if (_left.Contains(fightId) || IsWaiting) {
                return BarrierDecision.None;
            }

            WaitingAt = fightId;
            return BarrierDecision.Wait;
        }

        /// <summary>The player asked to stop waiting.</summary>
        public BarrierDecision LeaveRequested() {
            if (!IsWaiting) {
                return BarrierDecision.None;
            }

            _left.Add(WaitingAt);
            WaitingAt = null;
            return BarrierDecision.Leave;
        }

        /// <summary>The server announced that everyone is waiting at a fight.</summary>
        public BarrierDecision ReleaseReceived(string fightId) {
            if (WaitingAt != fightId) {
                return BarrierDecision.None;
            }

            WaitingAt = null;
            _released.Add(fightId);
            return BarrierDecision.Release;
        }

        /// <summary>The connection ended; a held fight goes on as in single player.</summary>
        public BarrierDecision Disconnected() {
            if (!IsWaiting) {
                return BarrierDecision.None;
            }

            WaitingAt = null;
            return BarrierDecision.Release;
        }

        /// <summary>The knight is away from a fight's start.</summary>
        public BarrierDecision AwayFromStart(string fightId) =>
            _left.Remove(fightId) ? BarrierDecision.Rearm : BarrierDecision.None;

        public bool HasLeft(string fightId) => _left.Contains(fightId);

        /// <summary>A new room was loaded: nothing from the previous one still applies.</summary>
        public void SceneChanged() {
            WaitingAt = null;
            _left.Clear();
            _released.Clear();
        }
    }
}
