using System.Collections.Generic;

namespace Sincroniza.Core.Session
{
    public enum CombatStatus : byte
    {
        Unknown = 0,
        Alive = 1,
        Dead = 2,
        Spectating = 3,
    }

    public sealed class CombatRoster
    {
        private readonly Dictionary<ushort, CombatState> _players = new Dictionary<ushort, CombatState>();

        public IReadOnlyDictionary<ushort, CombatState> Players => _players;

        public CombatStatus StatusOf(ushort id) => _players.TryGetValue(id, out var state) ? state.Status : CombatStatus.Unknown;

        public bool Update(ushort id, CombatStatus status, uint sequence)
        {
            if (status < CombatStatus.Alive || status > CombatStatus.Spectating) return false;
            if (_players.TryGetValue(id, out var current) && (int)(sequence - current.Sequence) <= 0) return false;

            _players[id] = new CombatState(status, sequence);
            return true;
        }

        public void Remove(ushort id) => _players.Remove(id);
        public void Clear() => _players.Clear();
    }

    public sealed class CombatState
    {
        public CombatState(CombatStatus status, uint sequence)
        {
            Status = status;
            Sequence = sequence;
        }

        public CombatStatus Status { get; }
        public uint Sequence { get; }
    }
}
