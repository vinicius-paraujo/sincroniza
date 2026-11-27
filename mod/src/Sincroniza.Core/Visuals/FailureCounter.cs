using System.Collections.Generic;

namespace Sincroniza.Core.Visuals;

/// <summary>
/// Decides how a repeated failure is logged. The first occurrence of a cause in an owner is logged in full; after that
/// only the running total is logged, every <see cref="Period"/> occurrences, so a failure that keeps coming back cannot
/// flood the log while the mechanism keeps retrying.
/// </summary>
public sealed class FailureCounter
{
    public const int Period = 300;

    private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();

    /// <returns>Zero for a first occurrence, the total when it is due, or -1 when nothing is logged.</returns>
    public int Record(string owner, string cause)
    {
        string key = owner + "\n" + cause;
        _counts.TryGetValue(key, out int count);
        _counts[key] = ++count;
        if (count == 1) return 0;
        return count % Period == 0 ? count : -1;
    }
}
