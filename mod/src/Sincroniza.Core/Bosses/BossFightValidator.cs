using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Sincroniza.Core.Bosses {
    /// <summary>
    /// Checks that a fight description is complete, so a broken data file is caught by the tests
    /// instead of failing silently during a fight.
    /// </summary>
    public static class BossFightValidator {
        private static readonly Regex IdFormat = new Regex("^[a-z0-9]+(-[a-z0-9]+)*$");

        public static IReadOnlyList<string> Problems(BossFight fight) {
            var problems = new List<string>();
            if (fight == null) {
                problems.Add("the file is empty");
                return problems;
            }

            if (string.IsNullOrEmpty(fight.Id) || !IdFormat.IsMatch(fight.Id)) {
                problems.Add("the id must be lowercase words joined by hyphens");
            }

            if (string.IsNullOrEmpty(fight.Name)) problems.Add("the name is missing");
            if (fight.Scenes == null || fight.Scenes.Count == 0) problems.Add("no scene is listed");
            if (fight.Bosses == null || fight.Bosses.Count == 0) problems.Add("no boss object is listed");

            if (fight.Starts == null || fight.Starts.Count == 0) {
                problems.Add("no way to start the fight is listed");
            } else {
                for (var i = 0; i < fight.Starts.Count; i++) {
                    var start = fight.Starts[i];
                    if (Missing(start.Object, start.Fsm, start.FromState, start.Event)) {
                        problems.Add($"start {i + 1} needs object, fsm, fromState and event");
                    }
                }
            }

            if (fight.End == null) {
                problems.Add("the end of the fight is missing");
            } else if (fight.End.Kind == FightEndKind.FsmState && Missing(fight.End.Object, fight.End.Fsm, fight.End.State)) {
                problems.Add("an fsmState end needs object, fsm and state");
            }

            return problems;
        }

        private static bool Missing(params string[] values) => values.Any(string.IsNullOrEmpty);
    }
}
