using System.Collections.Generic;

namespace Sincroniza.Core.Barrier
{
    /// <summary>What the client should do in response to an event at a fight's start.</summary>
    public enum BarrierDecision
    {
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
    public sealed class BarrierSession
    {
        private readonly HashSet<string> _left = new HashSet<string>();
        private readonly HashSet<string> _released = new HashSet<string>();

        /// <summary>The fight the local knight is waiting at, or null.</summary>
        public string WaitingAt { get; private set; }

        public bool IsWaiting => WaitingAt != null;

        /// <summary>Everyone is here and the countdown before the fight is running.</summary>
        public bool IsCounting { get; private set; }

        /// <summary>The server started or cancelled a countdown. Returns whether it concerns the local wait.</summary>
        public bool CountdownReceived(string fightId, bool running)
        {
            if (WaitingAt != fightId) return false;
            IsCounting = running;
            return true;
        }

        // A simultaneous arrival can establish a different point; retry by walking there, without cancelling the start.
        public void ArrivalRejected() => Stop();

        /// <summary>The game tried to start a fight and the start is now held.</summary>
        /// <param name="connected">Without a server there is nobody to wait for.</param>
        public BarrierDecision StartReached(string fightId, bool connected)
        {
            // Several entrances or a recurring preparation state can reach the same encounter again.
            if (!connected || _released.Contains(fightId))
            {
                return BarrierDecision.Release;
            }

            // A player who left stays free until it walks away; the start stays held meanwhile.
            if (_left.Contains(fightId) || IsWaiting)
            {
                return BarrierDecision.None;
            }

            WaitingAt = fightId;
            return BarrierDecision.Wait;
        }

        /// <summary>The player asked to stop waiting.</summary>
        public BarrierDecision LeaveRequested()
        {
            // The others are already committed to the countdown; a late exit would release them without this player.
            if (!IsWaiting || IsCounting)
            {
                return BarrierDecision.None;
            }

            _left.Add(WaitingAt);
            Stop();
            return BarrierDecision.Leave;
        }

        /// <summary>The server released the fight at the end of the countdown.</summary>
        public BarrierDecision ReleaseReceived(string fightId)
        {
            // The server can release just after the player cancels or before another local start fires.
            _released.Add(fightId);
            if (WaitingAt != fightId)
            {
                return IsWaiting ? BarrierDecision.None : BarrierDecision.Release;
            }

            Stop();
            return BarrierDecision.Release;
        }

        /// <summary>The connection ended; a held fight goes on as in single player.</summary>
        public BarrierDecision Disconnected()
        {
            if (!IsWaiting)
            {
                return BarrierDecision.None;
            }

            Stop();
            return BarrierDecision.Release;
        }

        /// <summary>The knight is away from a fight's start.</summary>
        public BarrierDecision AwayFromStart(string fightId) =>
            _left.Remove(fightId) ? BarrierDecision.Rearm : BarrierDecision.None;

        private void Stop()
        {
            WaitingAt = null;
            IsCounting = false;
        }

        public bool HasReleased(string fightId) => _released.Contains(fightId);

        public bool HasLeft(string fightId) => _left.Contains(fightId);

        /// <summary>A new room was loaded: nothing from the previous one still applies.</summary>
        public void SceneChanged()
        {
            Stop();
            _left.Clear();
            _released.Clear();
        }
    }
}
