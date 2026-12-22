using System.Collections.Generic;

namespace Sincroniza.Core.Spectating;

public sealed class WatchedPlayer
{
    private readonly List<ushort> _players = new List<ushort>();
    public ushort? Current { get; private set; }

    /// <summary>The living players in the order the switch goes through them.</summary>
    public IReadOnlyList<ushort> Players => _players;

    public void Update(IEnumerable<ushort> living)
    {
        _players.Clear();
        _players.AddRange(living);
        _players.Sort();
        if (_players.Count == 0)
        {
            Current = null;
        }
        else if (!Current.HasValue || !_players.Contains(Current.Value))
        {
            int next = Current.HasValue ? _players.FindIndex(id => id > Current.Value) : 0;
            Current = _players[next < 0 ? 0 : next];
        }
    }

    public void Move(int direction)
    {
        if (_players.Count == 0 || direction == 0) return;
        int index = Current.HasValue ? _players.IndexOf(Current.Value) : 0;
        Current = _players[(index + (direction > 0 ? 1 : -1) + _players.Count) % _players.Count];
    }

    public void Reset()
    {
        _players.Clear();
        Current = null;
    }
}
