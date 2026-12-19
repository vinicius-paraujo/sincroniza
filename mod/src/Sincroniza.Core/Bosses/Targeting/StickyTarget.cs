using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Bosses.Targeting;

/// <summary>
/// Chooses the nearest player, but keeps the current target until another player is clearly nearer.
/// </summary>
/// <remarks>
/// Ordinary enemies choose on every state entry. With two players at similar distances the nearest one changes
/// all the time, and an enemy that always followed it would turn back and forth between them.
/// </remarks>
public static class StickyTarget
{
    /// <summary>Another player must be nearer than this share of the current target's distance.</summary>
    public const double Ratio = 0.7;

    /// <summary>Another player must also be nearer by at least this many units.</summary>
    public const double MinimumGap = 2.0;

    public static int? Choose(double x, double y, IEnumerable<TargetCandidate> players, int? current)
    {
        var eligible = players.Where(Eligible).ToList();
        int? nearest = NearestTarget.Choose(x, y, eligible);
        TargetCandidate kept = current.HasValue ? eligible.FirstOrDefault(player => player.Id == current.Value) : null;
        if (kept == null || !nearest.HasValue || nearest == kept.Id) return nearest;

        double keptDistance = Distance(x, y, kept);
        double nearestDistance = Distance(x, y, eligible.First(player => player.Id == nearest.Value));
        bool clearlyNearer = nearestDistance < keptDistance * Ratio && keptDistance - nearestDistance >= MinimumGap;
        return clearlyNearer ? nearest : kept.Id;
    }

    private static bool Eligible(TargetCandidate player) => player.Alive && player.Present && !player.Spectating;

    private static double Distance(double x, double y, TargetCandidate player) =>
        Math.Sqrt((player.X - x) * (player.X - x) + (player.Y - y) * (player.Y - y));
}
