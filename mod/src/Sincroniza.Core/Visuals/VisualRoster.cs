using System.Collections.Generic;

namespace Sincroniza.Core.Visuals;

public sealed class VisualRoster
{
    private readonly Dictionary<ushort, VisualState> _players = new Dictionary<ushort, VisualState>();
    public IReadOnlyDictionary<ushort, VisualState> Players => _players;
    public SkinChoice Get(ushort player) => _players.TryGetValue(player, out VisualState state) ? state.Visual : SkinChoice.Default;
    public bool Set(ushort player, SkinChoice visual, SkinChoice hud, uint sequence)
    {
        // Reliable delivery can still be out of order, including a snapshot racing with a new choice.
        if (_players.TryGetValue(player, out VisualState current) && (int)(sequence - current.Sequence) <= 0) return false;
        _players[player] = new VisualState(visual, hud, sequence);
        return true;
    }
    public void Remove(ushort player) => _players.Remove(player);
    public void Clear() => _players.Clear();
}

public sealed class VisualState
{
    public VisualState(SkinChoice visual, SkinChoice hud, uint sequence) { Visual = visual; Hud = hud; Sequence = sequence; }
    public SkinChoice Visual { get; }
    /// <summary>The player's HUD, which only the waiting band shows to the others.</summary>
    public SkinChoice Hud { get; }
    public uint Sequence { get; }
}
