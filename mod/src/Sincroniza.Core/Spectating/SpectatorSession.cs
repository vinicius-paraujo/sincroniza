namespace Sincroniza.Core.Spectating {
    public enum SpectatorPhase {
        None,
        Dying,
        Returning,
        Watching,
        Leaving,
    }

    public sealed class SpectatorSession {
        private bool _ended;
        public SpectatorPhase Phase { get; private set; }
        public string FightId { get; private set; }
        public uint Instance { get; private set; }

        public bool Die(string fightId, uint instance) {
            if (Phase != SpectatorPhase.None) return false;
            FightId = fightId;
            Instance = instance;
            _ended = false;
            Phase = SpectatorPhase.Dying;
            return true;
        }

        public bool RespawnReady() {
            if (Phase != SpectatorPhase.Dying) return false;
            Phase = _ended ? SpectatorPhase.Leaving : SpectatorPhase.Returning;
            return Phase == SpectatorPhase.Returning;
        }

        public void Arrived() {
            if (Phase == SpectatorPhase.Returning) Phase = SpectatorPhase.Watching;
        }

        public void End(string fightId, uint instance) {
            if (FightId == fightId && Instance == instance) Disconnect();
        }

        public void Disconnect() {
            _ended = true;
            // The game's death animation and save must finish even when the fight has already ended.
            if (Phase == SpectatorPhase.Returning || Phase == SpectatorPhase.Watching) Phase = SpectatorPhase.Leaving;
        }

        public void Reset() {
            Phase = SpectatorPhase.None;
            FightId = null;
            Instance = 0;
            _ended = false;
        }
    }
}
