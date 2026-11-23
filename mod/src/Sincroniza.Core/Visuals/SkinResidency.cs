using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Visuals;

/// <summary>
/// Decides which skin pack sheets stay in memory. Each skin takes about 70 MB once decoded, so a pack of a dozen
/// skins cannot all be loaded at once. Skins worn by someone always stay; of the others, only the most recently
/// used ones are kept, which covers browsing the menu back and forth.
/// </summary>
public sealed class SkinResidency
{
    private readonly int _spare;
    private readonly List<byte> _loaded = new List<byte>();

    /// <param name="spare">How many skins nobody wears may stay loaded.</param>
    public SkinResidency(int spare)
    {
        if (spare < 0) throw new ArgumentOutOfRangeException(nameof(spare));
        _spare = spare;
    }

    public bool IsLoaded(byte id) => _loaded.Contains(id);

    /// <summary>Marks a skin as just used, loaded or not.</summary>
    public void Touch(byte id)
    {
        _loaded.Remove(id);
        _loaded.Add(id);
    }

    /// <returns>The skins to unload now, never one that is worn.</returns>
    public IReadOnlyList<byte> Evict(ICollection<byte> worn)
    {
        var idle = _loaded.Where(id => !worn.Contains(id)).ToList();
        var evicted = idle.Take(Math.Max(0, idle.Count - _spare)).ToList();
        foreach (byte id in evicted) _loaded.Remove(id);
        return evicted;
    }

    public void Forget(byte id) => _loaded.Remove(id);
}
