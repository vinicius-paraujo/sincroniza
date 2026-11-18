namespace Sincroniza.Core.Session
{
    public enum ReconnectionState { Connected, Stalled, Reconnecting, Restored, Failed }

    /// <summary>
    /// What a client that lost the server does, decided from connection events and the clock. A short stall may
    /// end on its own; a longer one usually means the tunnel came back on another port, where the old session can
    /// never resume, so the client starts over with a new connection that the server lets replace the old one.
    /// </summary>
    public sealed class ReconnectionSession
    {
        public const float ReconnectAfterSeconds = 10f;
        public const float RetrySeconds = 5f;
        public const float GiveUpSeconds = 120f;
        public const float RestoredSeconds = 1.5f;

        private float _since;
        private float _lastAttempt;
        private float _restoredAt;

        public ReconnectionState State { get; private set; } = ReconnectionState.Connected;
        public int Attempt { get; private set; }

        /// <summary>Whether the game stays paused: from the stall until the player is back or gives up.</summary>
        public bool Frozen => State == ReconnectionState.Stalled || State == ReconnectionState.Reconnecting;

        public float Elapsed(float now) => now - _since;

        public void Stall(float now)
        {
            if (State != ReconnectionState.Connected && State != ReconnectionState.Restored) return;
            State = ReconnectionState.Stalled;
            _since = now;
            Attempt = 0;
        }

        public void Resume(float now)
        {
            if (Frozen) Restore(now);
        }

        /// <summary>The old session ended, by timeout or because the client dropped it to start over.</summary>
        public void Lost(float now)
        {
            if (State == ReconnectionState.Connected || State == ReconnectionState.Restored)
            {
                _since = now;
                Attempt = 0;
            }
            else if (State != ReconnectionState.Stalled)
            {
                return;
            }

            State = ReconnectionState.Reconnecting;
            _lastAttempt = float.NegativeInfinity;
        }

        public void Connected(float now)
        {
            if (State == ReconnectionState.Reconnecting) Restore(now);
        }

        /// <summary>True once per stall when the old session should be dropped to reconnect from scratch.</summary>
        public bool ShouldDropSession(float now) =>
            State == ReconnectionState.Stalled && Elapsed(now) >= ReconnectAfterSeconds;

        /// <summary>True when a new connection attempt is due; counts the attempt.</summary>
        public bool ShouldAttempt(float now)
        {
            if (State != ReconnectionState.Reconnecting || now - _lastAttempt < RetrySeconds) return false;
            _lastAttempt = now;
            Attempt++;
            return true;
        }

        public void Tick(float now)
        {
            if (Frozen && Elapsed(now) >= GiveUpSeconds)
            {
                State = ReconnectionState.Failed;
            }
            else if (State == ReconnectionState.Restored && now - _restoredAt >= RestoredSeconds)
            {
                State = ReconnectionState.Connected;
            }
        }

        /// <summary>The player left for the menu, or the failure was acknowledged; nothing is pending anymore.</summary>
        public void Reset()
        {
            State = ReconnectionState.Connected;
            Attempt = 0;
        }

        private void Restore(float now)
        {
            State = ReconnectionState.Restored;
            _restoredAt = now;
        }
    }
}
