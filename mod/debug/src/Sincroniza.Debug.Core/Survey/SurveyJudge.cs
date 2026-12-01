using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sincroniza.Debug.Core.Survey;

/// <summary>
/// Judges the surveys of a room after the changes of scene host: each copy on its own, the two copies against each
/// other and the scene host against the control, where the room never changed hands.
/// </summary>
public static class SurveyJudge
{
    /// <summary>How far apart in time two samples may be to stand for the same instant, given the replica's lag.</summary>
    private const long MatchWindowMs = 500;
    private const float ScaleTolerance = 0.05f;

    /// <summary>An entity shown by two objects at once on one copy: a replica beside an original that still runs.</summary>
    public static IEnumerable<string> Copies(EnemySurvey survey, string side) => survey.Samples
        .Where(sample => sample.ActiveCopies > 1)
        .GroupBy(sample => sample.Id)
        .Select(group => $"{side}: entity {group.Key} ({group.First().Name}) had {group.Max(s => s.ActiveCopies)} active objects in {group.Count()} samples");

    /// <summary>
    /// Where each entity is and how large it is drawn, on both copies at the same instants. The replica follows
    /// with a lag, so each sample is compared with the nearest one of the other copy within the window, and the
    /// median of those distances is judged.
    /// </summary>
    public static IEnumerable<string> Bodies(EnemySurvey mine, EnemySurvey theirs, float tolerance)
    {
        foreach (IGrouping<int, EnemySample> entity in mine.Samples.GroupBy(sample => sample.Id))
        {
            var other = theirs.Samples.Where(sample => sample.Id == entity.Key).ToList();
            if (other.Count == 0)
            {
                yield return $"entity {entity.Key} ({entity.First().Name}) shown here and absent on the other copy";
                continue;
            }

            var distances = new List<double>();
            var scales = new List<double>();
            foreach (EnemySample sample in entity)
            {
                var near = other.Where(o => Math.Abs(o.Ms - sample.Ms) <= MatchWindowMs).ToList();
                if (near.Count == 0) continue;
                distances.Add(near.Min(o => Distance(sample, o)));
                scales.Add(near.Min(o => Math.Max(Math.Abs(o.ScaleX - sample.ScaleX), Math.Abs(o.ScaleY - sample.ScaleY))));
            }

            if (distances.Count == 0)
            {
                yield return $"entity {entity.Key} ({entity.First().Name}): no samples at the same instants";
                continue;
            }

            double distance = Median(distances), scale = Median(scales);
            if (distance > tolerance) yield return Invariant($"entity {entity.Key} ({entity.First().Name}) {distance:0.00} apart between the copies");
            if (scale > ScaleTolerance) yield return Invariant($"entity {entity.Key} ({entity.First().Name}) scale differs by {scale:0.00} between the copies");
        }
    }

    /// <summary>The objects of the surveyed kinds each copy shows: a duplicate on one copy is one too many.</summary>
    public static IEnumerable<string> Counts(EnemySurvey mine, EnemySurvey other, string against)
    {
        if (mine.VisibleCount != other.VisibleCount)
        {
            yield return $"{mine.VisibleCount} enemies of the kind active here, {other.VisibleCount} {against}";
        }
    }

    /// <summary>The entities the scene host runs at the end: the same ones the control left active.</summary>
    public static IEnumerable<string> ActiveEntities(EnemySurvey host, EnemySurvey reference)
    {
        foreach (int id in reference.ActiveEntities.Except(host.ActiveEntities)) yield return $"entity {id} active in the control, inactive on the scene host";
        foreach (int id in host.ActiveEntities.Except(reference.ActiveEntities)) yield return $"entity {id} active on the scene host, inactive in the control";
    }

    /// <summary>Each required entry, possibly alternatives separated by a bar, was seen by either copy.</summary>
    public static IEnumerable<string> Required(IEnumerable<string> required, IEnumerable<EnemySurvey> surveys)
    {
        var seen = new HashSet<string>(surveys.SelectMany(survey => survey.States));
        return required.Where(entry => !entry.Split('|').Any(state => seen.Contains(state.Trim())))
            .Select(entry => $"never reached {entry}");
    }

    private static double Distance(EnemySample a, EnemySample b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static double Median(List<double> values)
    {
        values.Sort();
        int middle = values.Count / 2;
        return values.Count % 2 == 1 ? values[middle] : (values[middle - 1] + values[middle]) / 2;
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}
