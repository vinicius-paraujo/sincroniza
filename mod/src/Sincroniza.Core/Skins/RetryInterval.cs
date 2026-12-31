using System.Collections.Generic;
using Sincroniza.Core.Visuals;

namespace Sincroniza.Core.Skins;

/// <summary>Spaces the requests for an entry whose download may fail.</summary>
public sealed class RetryInterval
{
    /// <summary>The least time between two requests for the same entry.</summary>
    public const float Seconds = 30f;

    private readonly Dictionary<SkinChoice, float> _nextAt = new Dictionary<SkinChoice, float>();

    /// <returns>Whether the entry may be requested now; if so, the next request waits for the interval.</returns>
    public bool TryAsk(SkinChoice choice, float now)
    {
        if (_nextAt.TryGetValue(choice, out float next) && now < next) return false;
        _nextAt[choice] = now + Seconds;
        return true;
    }

    public void Reset() => _nextAt.Clear();
}
