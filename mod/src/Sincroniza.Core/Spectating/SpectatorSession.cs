namespace Sincroniza.Core.Spectating
{
    public enum SpectatorPhase
    {
        None,
        Dying,
        Returning,
        Watching,
        Leaving,
    }

    public sealed class SpectatorSession
    {
        private const float RecoverySeconds = 10f;
        // A native death with its shade and save takes a few seconds; far beyond that the respawn was lost.
        public const float DeathSeconds = 30f;
        // Entering a room takes a second or two; an entry that never finishes would keep the screen dark.
        public const float EntrySeconds = 15f;
        private float _unavailableSeconds;
        private float _dyingSeconds;
        private float _enteringSeconds;
        private bool _ended;
        public SpectatorPhase Phase { get; private set; }
        public string FightId { get; private set; }
        public uint Instance { get; private set; }

        public bool Die(string fightId, uint instance)
        {
            if (Phase != SpectatorPhase.None) return false;
            FightId = fightId;
            Instance = instance;
            _ended = false;
            _unavailableSeconds = 0f;
            Phase = SpectatorPhase.Dying;
            return true;
        }

        public bool Observe(string fightId, uint instance)
        {
            if (!Die(fightId, instance)) return false;
            Phase = SpectatorPhase.Returning;
            return true;
        }

        public bool RespawnReady()
        {
            if (Phase != SpectatorPhase.Dying) return false;
            Phase = _ended ? SpectatorPhase.Leaving : SpectatorPhase.Returning;
            return Phase == SpectatorPhase.Returning;
        }

        public void Arrived()
        {
            if (Phase == SpectatorPhase.Returning) Phase = SpectatorPhase.Watching;
            _enteringSeconds = 0f;
        }

        // A lost replica or interrupted camera routine must not retain the death fade forever.
        public void Tick(bool hasTarget, bool cameraReady, float elapsedSeconds)
        {
            if (Phase != SpectatorPhase.Watching) return;
            _unavailableSeconds = hasTarget && cameraReady ? 0f : _unavailableSeconds + elapsedSeconds;
            if (_unavailableSeconds >= RecoverySeconds) Phase = SpectatorPhase.Leaving;
        }

        /// <summary>
        /// True once a death never reached its respawn. The session is cleared, so the native flow owns the screen again.
        /// </summary>
        public bool DeathStalled(float elapsedSeconds)
        {
            if (Phase != SpectatorPhase.Dying) { _dyingSeconds = 0f; return false; }
            _dyingSeconds += elapsedSeconds;
            if (_dyingSeconds < DeathSeconds) return false;
            Reset();
            return true;
        }

        /// <summary>
        /// True once a return or a pending exit waited too long for the room entry to finish. A return gives up
        /// and leaves, so the knight goes to the bench instead of waiting behind the dark screen.
        /// </summary>
        public bool EntryStalled(bool entering, float elapsedSeconds)
        {
            if (!entering || (Phase != SpectatorPhase.Returning && Phase != SpectatorPhase.Leaving))
            {
                _enteringSeconds = 0f;
                return false;
            }
            _enteringSeconds += elapsedSeconds;
            if (_enteringSeconds < EntrySeconds) return false;
            _enteringSeconds = 0f;
            Phase = SpectatorPhase.Leaving;
            return true;
        }

        public void End(string fightId, uint instance)
        {
            if (FightId == fightId && Instance == instance) Disconnect();
        }

        public void Disconnect()
        {
            _ended = true;
            // The game's death animation and save must finish even when the fight has already ended.
            if (Phase == SpectatorPhase.Returning || Phase == SpectatorPhase.Watching) Phase = SpectatorPhase.Leaving;
        }

        public void Reset()
        {
            Phase = SpectatorPhase.None;
            FightId = null;
            Instance = 0;
            _ended = false;
            _unavailableSeconds = 0f;
            _dyingSeconds = 0f;
            _enteringSeconds = 0f;
        }
    }
}
