using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Sincroniza.Debug.Core
{
    /// <summary>
    /// Turns a finished run into the plain-text report read after the game closes.
    /// </summary>
    public static class ReportFormatter
    {
        public static IReadOnlyList<string> Format(string scenarioName, ScenarioRunner runner, int totalSteps)
        {
            var lines = new List<string> {
                $"Scenario: {scenarioName}",
                $"Result: {(runner.Cancelled ? "CANCELLED" : runner.Failed ? "FAILED" : runner.Inconclusive ? "INCONCLUSIVE" : runner.IsFinished ? "PASSED" : "RUNNING")}",
                $"Fidelity: {runner.Fidelity} ({runner.ForcedSteps} forced steps)",
                $"Steps: {runner.Records.Count} of {totalSteps} run",
                string.Empty,
            };

            lines.AddRange(runner.Records.Select((record, index) => string.Format(CultureInfo.InvariantCulture,
                "{0,2}. [{1}] {2} ({3:0.00} s){4}",
                index + 1,
                record.Result.State == StepState.Succeeded ? "ok" : record.Result.State == StepState.Inconclusive ? "INCONCLUSIVE" : "FAIL",
                record.Description,
                record.Seconds,
                string.IsNullOrEmpty(record.Result.Message) ? string.Empty : " - " + record.Result.Message)));

            return lines;
        }
    }
}
