using System;
using System.Collections.Generic;

namespace Sincroniza.Core.Collection;

/// <summary>The server's answer to a request to take an item source.</summary>
public enum GrantReply
{
    /// <summary>The source was free; the requester takes it and every other copy must remove it.</summary>
    First,
    /// <summary>The requester already took the source and asks again, after a lost answer or a reconnection.</summary>
    Repeated,
    /// <summary>Someone else took the source; the requester removes it without its effect.</summary>
    Denied,
}

/// <summary>
/// Decides which player takes each item source of the shared world. A source is one object in one room, such as a
/// mask shard, and its effect must happen once however many copies of the game touch it. The server asks in the
/// order the requests arrive, so two players touching the same source at once are told apart here.
/// </summary>
public sealed class SourceGrants
{
    private readonly Dictionary<(string Scene, string Id), string> _owners = new Dictionary<(string, string), string>();

    /// <param name="scene">The room of the source.</param>
    /// <param name="id">The name of the source object in that room.</param>
    /// <param name="requester">A stable identity of the player, which survives a reconnection.</param>
    /// <param name="takenBefore">Whether the shared save already records the source as taken, from a past session.</param>
    public GrantReply Request(string scene, string id, string requester, bool takenBefore)
    {
        if (string.IsNullOrEmpty(scene) || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(requester))
            throw new ArgumentException("A request needs the room, the source and the requester.");
        if (_owners.TryGetValue((scene, id), out string owner))
            return owner == requester ? GrantReply.Repeated : GrantReply.Denied;
        // Taken in a past session: nobody here owns it, so nobody may take it again.
        if (takenBefore) return GrantReply.Denied;
        _owners.Add((scene, id), requester);
        return GrantReply.First;
    }
}
