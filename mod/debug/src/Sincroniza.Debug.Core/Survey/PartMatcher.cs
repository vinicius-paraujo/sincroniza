using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sincroniza.Debug.Core.Survey;

/// <summary>
/// Compares two sets of loose parts name by name: the same number of each, each one within the tolerance of a
/// part of the other set. A part left behind by a copy that no longer runs its enemy shows as one too many.
/// </summary>
public static class PartMatcher
{
    public static IEnumerable<string> Differences(IEnumerable<PartSighting> found, IEnumerable<PartSighting> expected,
        IEnumerable<string> names, float tolerance, string against)
    {
        foreach (string name in names)
        {
            var mine = found.Where(part => part.Name == name).ToList();
            var theirs = expected.Where(part => part.Name == name).ToList();
            if (mine.Count != theirs.Count)
            {
                yield return $"{name}: {mine.Count} active here, {theirs.Count} {against} ({Points(mine)} / {Points(theirs)})";
                continue;
            }

            // Greedy nearest matching is enough: parts of one name stand metres apart in every surveyed room.
            var left = new List<PartSighting>(theirs);
            foreach (PartSighting part in mine)
            {
                PartSighting nearest = left.OrderBy(other => Distance(part, other)).First();
                left.Remove(nearest);
                if (Distance(part, nearest) > tolerance)
                {
                    yield return $"{name} at {Point(part)}, nearest {against} at {Point(nearest)}";
                }
            }
        }
    }

    private static double Distance(PartSighting a, PartSighting b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static string Point(PartSighting part) => string.Format(CultureInfo.InvariantCulture, "{0:0.0},{1:0.0}", part.X, part.Y);

    private static string Points(IEnumerable<PartSighting> parts) => string.Join(" ", parts.Select(Point));
}
