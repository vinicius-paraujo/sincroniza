using System;
using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Visuals;

namespace Sincroniza.Core.Skins;

/// <summary>
/// Decides when the catalog must be read again because someone wears an entry it lacks, such as one published after
/// this copy read it. An entry the site does not list either is not asked about again until the session ends.
/// </summary>
public sealed class UnlistedSkins
{
    /// <summary>The least time between two readings, so a silent site is not asked in a loop.</summary>
    public const float IntervalSeconds = 30f;

    private readonly HashSet<SkinChoice> _asked = new HashSet<SkinChoice>();
    private readonly HashSet<SkinChoice> _settled = new HashSet<SkinChoice>();
    private float _nextAt = float.NegativeInfinity;

    /// <param name="worn">The entries the other players use.</param>
    /// <param name="listed">Whether the catalog in use lists an entry.</param>
    /// <param name="now">The current time in seconds.</param>
    /// <returns>Whether to read the catalog again now.</returns>
    public bool ShouldRefresh(IEnumerable<SkinChoice> worn, Func<SkinChoice, bool> listed, float now)
    {
        if (now < _nextAt) return false;
        var unlisted = worn.Where(choice => !_settled.Contains(choice) && !listed(choice)).ToList();
        if (unlisted.Count == 0) return false;
        _asked.UnionWith(unlisted);
        _nextAt = now + IntervalSeconds;
        return true;
    }

    /// <summary>A reading ended. Only an answer from the site settles the entries it was asked about.</summary>
    public void Answered(bool online)
    {
        if (online) _settled.UnionWith(_asked);
        _asked.Clear();
    }

    /// <summary>A new session asks again about everything.</summary>
    public void Reset()
    {
        _asked.Clear();
        _settled.Clear();
    }
}
