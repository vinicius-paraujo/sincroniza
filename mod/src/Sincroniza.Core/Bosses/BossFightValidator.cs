using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sincroniza.Core.Bosses
{
    /// <summary>
    /// Checks that a fight description is complete, so a broken data file is caught by the tests
    /// instead of failing silently during a fight.
    /// </summary>
    public static class BossFightValidator
    {
        private static readonly Regex IdFormat = new Regex("^[a-z0-9]+(-[a-z0-9]+)*$");

        public static IReadOnlyList<string> Problems(BossFight fight)
        {
            var problems = new List<string>();
            if (fight == null)
            {
                problems.Add("the file is empty");
                return problems;
            }

            if (string.IsNullOrEmpty(fight.Id) || !IdFormat.IsMatch(fight.Id))
            {
                problems.Add("the id must be lowercase words joined by hyphens");
            }

            if (string.IsNullOrEmpty(fight.Name)) problems.Add("the name is missing");
            if (fight.Scenes == null || fight.Scenes.Count == 0) problems.Add("no scene is listed");
            if (fight.Bosses == null || (fight.Bosses.Count == 0 && fight.End?.Kind != FightEndKind.FsmState))
            {
                problems.Add("a fight without boss objects needs an fsmState end");
            }

            if (fight.RequiresHit && fight.AreaArrival) problems.Add("a hit confirmation cannot be replaced by area arrival");
            if (fight.AreaArrival && fight.Starts.Any(start => !start.CountsArrival))
                problems.Add("a dream nail confirmation cannot be replaced by area arrival");
            if (fight.RequiresHit && (fight.Bosses == null || fight.Bosses.Count == 0)) problems.Add("a hit confirmation needs a boss object");

            if (fight.Starts == null || fight.Starts.Count == 0)
            {
                problems.Add("no way to start the fight is listed");
            }
            else
            {
                for (var i = 0; i < fight.Starts.Count; i++)
                {
                    var start = fight.Starts[i];
                    if (Missing(start.Object, start.Fsm, start.FromState, start.Event))
                    {
                        problems.Add($"start {i + 1} needs object, fsm, fromState and event");
                    }
                    if (!start.CountsArrival && string.IsNullOrWhiteSpace(start.RearmState))
                        problems.Add($"start {i + 1} without arrival needs a native cleanup state");
                    if (start.EarlyEnd != null && (string.IsNullOrWhiteSpace(start.EarlyEnd) || start.EarlyEnd == start.Event))
                        problems.Add($"start {i + 1} has an early end that is empty or the start itself");
                }
            }

            if (fight.End == null)
            {
                problems.Add("the end of the fight is missing");
            }
            else if (fight.End.Kind == FightEndKind.FsmState && Missing(fight.End.Object, fight.End.Fsm, fight.End.State))
            {
                problems.Add("an fsmState end needs object, fsm and state");
            }
            if (fight.Locks?.Any(entry => entry.Until == LockUntil.End) == true && fight.End?.Kind != FightEndKind.FsmState)
                problems.Add("objects locked until the end need an fsmState end");
            if (fight.Locks?.Any(entry => entry == null || Missing(entry.Object, entry.Event)) == true)
                problems.Add("a lock needs an object and an event");
            if (fight.ArenaEnemies?.Any(string.IsNullOrWhiteSpace) ?? false)
                problems.Add("arena enemies need a name");
            if (fight.Mimics?.Any(spot => spot == null || Missing(spot.Scene, spot.Object)) == true)
                problems.Add("a mimic needs a scene and an object");
            if (fight.Mimics?.Where(spot => spot != null).GroupBy(spot => spot.Key).Any(group => group.Count() > 1) == true)
                problems.Add("a mimic is listed more than once");
            if (fight.LateMachines?.Any(late => late == null || Missing(late.Object, late.Fsm)) == true) problems.Add("a late machine needs its object and machine");
            if (fight.Corridor?.Any(string.IsNullOrWhiteSpace) == true) problems.Add("a corridor trigger needs a name");
            if (fight.Corridor?.Count > 255) problems.Add("a corridor holds at most 255 triggers");
            if (fight.Corridor?.Distinct().Count() != fight.Corridor?.Count) problems.Add("a corridor trigger is listed more than once");

            if (fight.WaitGate != null)
            {
                var paths = new[] { RetreatSide.Single, RetreatSide.Left, RetreatSide.Right }.Select(fight.WaitGate.PathOf).Where(path => path.Count > 0).ToList();
                if (paths.Count == 0 && string.IsNullOrWhiteSpace(fight.WaitGate.Exit)) problems.Add("a wait gate needs a recorded path or the exit it walks back to");
                if (paths.Any(path => !path.Exists(point => point.Grounded))) problems.Add("a recorded path needs a point on the ground to begin from");
                if (fight.WaitGate.Margin <= 0f) problems.Add("a wait gate needs a positive margin from its exit");
                if (fight.WaitGate.Below < 0f) problems.Add("a wait gate cannot reach a negative distance below its gates");
                // Most arenas lie between two gates; a room shut by one gate and its walls is measured from that
                // gate, and the arena editor widens and moves the area out to where the fight really ends.
                if (fight.WaitGate.Anchor == null && (fight.WaitGate.Gates == null || fight.WaitGate.Gates.Count(name => !string.IsNullOrWhiteSpace(name)) < 1))
                    problems.Add("a wait gate needs the battle gates that close the arena or an anchor for its area");
                // Players walk in from outside; a fight they must each start themselves has no inside to keep them in.
                if (!fight.AreaArrival) problems.Add("a wait gate needs area arrival");
            }

            if (fight.Targets == null)
            {
                problems.Add("targets must be a list");
            }
            else
            {
                if (fight.Bosses?.Count == 0 && fight.Targets.Count > 0) problems.Add("an encounter without bosses cannot change targets");
                for (var i = 0; i < fight.Targets.Count; i++)
                {
                    var target = fight.Targets[i];
                    if (target == null || Missing(target.Object, target.Fsm)
                        || target.Variables == null || target.Variables.Count == 0 || target.Variables.Any(string.IsNullOrWhiteSpace)
                        || target.SelectStates == null || target.SelectStates.Count == 0 || target.SelectStates.Any(string.IsNullOrWhiteSpace))
                    {
                        problems.Add($"target {i + 1} needs object, fsm, variables and selectStates");
                    }
                }

                if (fight.Targets.Where(t => t != null).GroupBy(t => new { t.Object, t.Fsm }).Any(g => g.Count() > 1))
                {
                    problems.Add("a target FSM is listed more than once");
                }
            }

            return problems;
        }

        private static bool Missing(params string[] values) => values.Any(string.IsNullOrEmpty);
    }
}
