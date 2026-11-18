using System.Collections.Generic;

namespace Sincroniza.Core.Visuals
{
    public sealed class VisualRoster
    {
        private readonly Dictionary<ushort, VisualState> _players = new Dictionary<ushort, VisualState>();
        public IReadOnlyDictionary<ushort, VisualState> Players => _players;
        public byte Get(ushort player) => _players.TryGetValue(player, out var state) ? state.Visual : VisualCatalog.Default;
        public bool Set(ushort player, byte visual, uint sequence)
        {
            if (!VisualCatalog.Contains(visual)) return false;
            // Reliable delivery can still be out of order, including a snapshot racing with a new choice.
            if (_players.TryGetValue(player, out var current) && (int)(sequence - current.Sequence) <= 0) return false;
            _players[player] = new VisualState(visual, sequence);
            return true;
        }
        public void Remove(ushort player) => _players.Remove(player);
        public void Clear() => _players.Clear();
    }

    public sealed class VisualState
    {
        public VisualState(byte visual, uint sequence) { Visual = visual; Sequence = sequence; }
        public byte Visual { get; }
        public uint Sequence { get; }
    }
}
