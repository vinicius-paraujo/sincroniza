using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Visuals;

/// <summary>
/// Decides which skin sheets stay in memory. Each skin takes about 70 MB once decoded, so the skins of a
/// catalog cannot all be loaded at once. Skins worn by someone always stay; of the others, only the most recently
/// used ones are kept, which covers browsing the menu back and forth.
/// </summary>
public sealed class SkinResidency
{
    private readonly int _spare;
    private readonly List<SkinChoice> _loaded = new List<SkinChoice>();

    /// <param name="spare">How many skins nobody wears may stay loaded.</param>
    public SkinResidency(int spare)
    {
        if (spare < 0) throw new ArgumentOutOfRangeException(nameof(spare));
        _spare = spare;
    }

    public bool IsLoaded(SkinChoice id) => _loaded.Contains(id);

    /// <summary>Marks a skin as just used, loaded or not.</summary>
    public void Touch(SkinChoice id)
    {
        _loaded.Remove(id);
        _loaded.Add(id);
    }

    /// <returns>The skins to unload now, never one that is worn.</returns>
    public IReadOnlyList<SkinChoice> Evict(ICollection<SkinChoice> worn)
    {
        var idle = _loaded.Where(id => !worn.Contains(id)).ToList();
        var evicted = idle.Take(Math.Max(0, idle.Count - _spare)).ToList();
        foreach (SkinChoice id in evicted) _loaded.Remove(id);
        return evicted;
    }

    public void Forget(SkinChoice id) => _loaded.Remove(id);
}
