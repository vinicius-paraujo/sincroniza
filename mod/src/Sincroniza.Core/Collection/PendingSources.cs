using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Collection;

/// <summary>What a copy does with a source it holds while the server decides.</summary>
public enum SourceOutcome
{
    /// <summary>Nothing waits for this answer; it is dropped.</summary>
    Ignore,
    /// <summary>The copy took the source: the game's own pickup goes on.</summary>
    Apply,
    /// <summary>Another copy took the source: the item leaves this room without its effect.</summary>
    Remove,
}

/// <summary>
/// The sources this copy has asked the server for and still holds. An unanswered request is given up after a
/// deadline, and the item stays in the room: taking it without an answer would count it again for every copy
/// whose connection wavered during the pickup.
/// </summary>
public sealed class PendingSources
{
    private readonly TimeSpan _deadline;
    private readonly Dictionary<(string Scene, string Id), DateTime> _asked = new Dictionary<(string, string), DateTime>();

    public PendingSources(TimeSpan deadline)
    {
        _deadline = deadline;
    }

    public bool IsWaiting(string scene, string id) => _asked.ContainsKey((scene, id));

    public void Ask(string scene, string id, DateTime now) => _asked[(scene, id)] = now + _deadline;

    public SourceOutcome Answer(string scene, string id, bool granted)
    {
        if (!_asked.Remove((scene, id))) return SourceOutcome.Ignore;
        return granted ? SourceOutcome.Apply : SourceOutcome.Remove;
    }

    /// <summary>Another copy took a source. While this copy waits, its own answer decides instead.</summary>
    public SourceOutcome Taken(string scene, string id) => IsWaiting(scene, id) ? SourceOutcome.Ignore : SourceOutcome.Remove;

    /// <summary>Gives up the requests whose deadline passed, and returns them.</summary>
    public IReadOnlyList<(string Scene, string Id)> Expire(DateTime now)
    {
        (string, string)[] late = _asked.Where(pair => pair.Value <= now).Select(pair => pair.Key).ToArray();
        foreach ((string, string) key in late) _asked.Remove(key);
        return late;
    }

    /// <summary>Gives up every request, as when the connection drops.</summary>
    public IReadOnlyList<(string Scene, string Id)> Abandon()
    {
        (string, string)[] all = _asked.Keys.ToArray();
        _asked.Clear();
        return all;
    }
}
