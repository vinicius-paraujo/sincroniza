using System;
using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Visuals;

namespace Sincroniza.Core.Skins;

/// <summary>
/// The skins other players wear that this copy has not downloaded. With automatic downloads they are simply
/// fetched; otherwise they wait for the player's answer, announced once per new request and answered for all of
/// them together. A refused skin stays refused until the session ends, and its players show the game's knight.
/// </summary>
public sealed class SkinRequests
{
    private readonly Dictionary<ushort, SkinChoice> _pending = new Dictionary<ushort, SkinChoice>();
    private readonly HashSet<KeyValuePair<ushort, SkinChoice>> _announced = new HashSet<KeyValuePair<ushort, SkinChoice>>();
    private readonly HashSet<SkinChoice> _declined = new HashSet<SkinChoice>();

    /// <summary>The players waiting on an answer and the skin each wears, by player.</summary>
    public IReadOnlyList<KeyValuePair<ushort, SkinChoice>> Pending => _pending.OrderBy(pair => pair.Key).ToList();

    /// <summary>Whether a request arrived since the last notice.</summary>
    public bool ShouldAnnounce => _pending.Any(pair => !_announced.Contains(pair));

    /// <param name="remote">Each remote player's known choice.</param>
    /// <param name="available">Whether a skin is downloaded or already on its way.</param>
    /// <param name="listed">Whether the catalog lists a skin; anything else cannot be downloaded.</param>
    /// <param name="automatic">Whether the player lets other players' skins download without asking.</param>
    /// <returns>The skins to download now; empty unless downloads are automatic.</returns>
    public IReadOnlyList<SkinChoice> Observe(IEnumerable<KeyValuePair<ushort, SkinChoice>> remote,
        Func<SkinChoice, bool> available, Func<SkinChoice, bool> listed, bool automatic)
    {
        var missing = remote.Where(pair => !pair.Value.IsDefault && listed(pair.Value) && !available(pair.Value)).ToList();
        _pending.Clear();
        if (automatic) return missing.Select(pair => pair.Value).Distinct().ToList();
        foreach (KeyValuePair<ushort, SkinChoice> pair in missing.Where(pair => !_declined.Contains(pair.Value))) _pending[pair.Key] = pair.Value;
        _announced.RemoveWhere(pair => !_pending.TryGetValue(pair.Key, out SkinChoice skin) || skin != pair.Value);
        return new SkinChoice[0];
    }

    public void Announced()
    {
        foreach (KeyValuePair<ushort, SkinChoice> pair in _pending) _announced.Add(pair);
    }

    /// <returns>The skins to download for every waiting request.</returns>
    public IReadOnlyList<SkinChoice> Accept()
    {
        var skins = _pending.Values.Distinct().ToList();
        _pending.Clear();
        return skins;
    }

    /// <summary>Refuses every waiting skin until the session ends.</summary>
    public void Decline()
    {
        foreach (SkinChoice skin in _pending.Values) _declined.Add(skin);
        _pending.Clear();
    }

    public bool IsDeclined(SkinChoice skin) => _declined.Contains(skin);

    /// <summary>A new session starts with no requests and nothing refused.</summary>
    public void Reset()
    {
        _pending.Clear();
        _announced.Clear();
        _declined.Clear();
    }
}
