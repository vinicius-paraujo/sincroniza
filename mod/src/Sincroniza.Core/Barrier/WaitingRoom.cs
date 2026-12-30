using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Barrier;

/// <summary>
/// The players waiting at the start of each boss fight. When the number waiting reaches the number the fight
/// requires, whether because the last player arrived or because someone it waited for left, a countdown begins;
/// the fight starts only if nothing changed when it finishes.
/// </summary>
public sealed class WaitingRoom
{
    /// <summary>How long everyone sees the countdown before the boss wakes.</summary>
    public const float CountdownSeconds = 3f;

    private readonly Dictionary<string, HashSet<ushort>> _waiting = new Dictionary<string, HashSet<ushort>>();
    private readonly Dictionary<string, WaitPoint> _points = new Dictionary<string, WaitPoint>();
    private readonly HashSet<string> _counting = new HashSet<string>();
    private readonly Func<string, int> _required;
    // The requirement last announced for each fight, so a recount only disturbs the waits it changes.
    private readonly Dictionary<string, int> _announced = new Dictionary<string, int>();

    /// <param name="required">How many players the fight with the given id waits for at this moment.</param>
    public WaitingRoom(Func<string, int> required)
    {
        _required = required;
    }

    /// <summary>Raised with the fight id when the countdown finished with everyone still waiting.</summary>
    public event Action<string> FightReady;

    /// <summary>Raised with the fight id when everyone is waiting; the caller finishes it after the countdown.</summary>
    public event Action<string> CountdownStarted;

    /// <summary>Raised with the fight id when someone leaves or joins during the countdown.</summary>
    public event Action<string> CountdownCancelled;

    /// <summary>Raised with the fight id whenever its waiting list changes.</summary>
    public event Action<string> Changed;

    public int Waiting(string fightId) => _waiting.TryGetValue(fightId, out HashSet<ushort> players) ? players.Count : 0;

    /// <summary>The players waiting at a fight.</summary>
    public IReadOnlyCollection<ushort> Players(string fightId) =>
        _waiting.TryGetValue(fightId, out HashSet<ushort> players) ? players.ToList() : new List<ushort>();

    public bool IsWaiting(string fightId, ushort playerId) =>
        _waiting.TryGetValue(fightId, out HashSet<ushort> players) && players.Contains(playerId);

    public bool IsCounting(string fightId) => _counting.Contains(fightId);

    /// <summary>Where everyone waits: the settled position of the first player, until the list empties.</summary>
    public WaitPoint? PointOf(string fightId) => _points.TryGetValue(fightId, out WaitPoint point) ? point : (WaitPoint?)null;

    /// <param name="anywhere">The client already checked that the knight is inside the arena's gates.</param>
    public bool Arrive(string fightId, ushort playerId, WaitPoint? at = null, bool anywhere = false)
    {
        if (at.HasValue && !at.Value.IsValid) return false;
        if (!anywhere && _points.TryGetValue(fightId, out WaitPoint point) && (!at.HasValue || !point.Contains(at.Value))) return false;
        // The first arrival fixes the point before Changed, so the announcement already carries it.
        if (at.HasValue && Waiting(fightId) == 0) _points[fightId] = at.Value;

        if (Waiting(fightId) == 0) _announced[fightId] = _required(fightId);

        // A player waits at one fight at a time; arriving elsewhere means it left the previous one.
        LeaveAll(playerId, except: fightId);

        if (!_waiting.TryGetValue(fightId, out HashSet<ushort> players))
        {
            players = new HashSet<ushort>();
            _waiting[fightId] = players;
        }

        if (players.Add(playerId))
        {
            Cancel(fightId);
            Changed?.Invoke(fightId);
            StartIfComplete(fightId);
        }
        return true;
    }

    public void Leave(string fightId, ushort playerId)
    {
        if (_waiting.TryGetValue(fightId, out HashSet<ushort> players) && players.Remove(playerId))
        {
            if (players.Count == 0) _points.Remove(fightId);
            Cancel(fightId);
            Changed?.Invoke(fightId);
        }
    }

    /// <summary>A disconnected player stops waiting everywhere.</summary>
    public void Remove(ushort playerId) => LeaveAll(playerId, except: null);

    /// <summary>
    /// Called when players joined, left or changed rooms. A lower requirement can complete a fight that was
    /// waiting for the player who left.
    /// </summary>
    public void Recount()
    {
        foreach (string fightId in _waiting.Keys.ToList())
        {
            int required = _required(fightId);
            if (_announced[fightId] == required) continue;
            _announced[fightId] = required;
            // Whoever joined or left must see the countdown again from the start.
            Cancel(fightId);
            Changed?.Invoke(fightId);
            StartIfComplete(fightId);
        }
    }

    /// <summary>
    /// Called when the countdown ends. Returns whether the fight started; a countdown cancelled or
    /// restarted in the meantime is not this one.
    /// </summary>
    public bool Finish(string fightId)
    {
        if (!_counting.Remove(fightId) || !IsComplete(fightId)) return false;
        _waiting.Remove(fightId);
        _points.Remove(fightId);
        FightReady?.Invoke(fightId);
        return true;
    }

    private void LeaveAll(ushort playerId, string except)
    {
        foreach (string fightId in _waiting.Keys.ToList())
        {
            if (fightId != except)
            {
                Leave(fightId, playerId);
            }
        }
    }

    private bool IsComplete(string fightId)
    {
        int required = _required(fightId);
        return required > 0 && Waiting(fightId) >= required;
    }

    private void Cancel(string fightId)
    {
        if (_counting.Remove(fightId)) CountdownCancelled?.Invoke(fightId);
    }

    private void StartIfComplete(string fightId)
    {
        if (!IsComplete(fightId) || !_counting.Add(fightId)) return;
        CountdownStarted?.Invoke(fightId);
    }
}
