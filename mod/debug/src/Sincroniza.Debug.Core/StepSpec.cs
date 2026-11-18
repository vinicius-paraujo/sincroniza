using System.Collections.Generic;

namespace Sincroniza.Debug.Core
{
    /// <summary>
    /// One step as written in a scenario file: the action name, its arguments and an optional time limit.
    /// </summary>
    public sealed class StepSpec
    {
        public string Action { get; set; }
        public Dictionary<string, string> Args { get; set; } = new Dictionary<string, string>();
        public double? TimeoutSeconds { get; set; }
        public string Phase { get; set; }

        public string Arg(string name)
        {
            if (Args == null || !Args.TryGetValue(name, out var value) || string.IsNullOrEmpty(value))
            {
                throw new ScenarioException($"Step '{Action}' needs the argument '{name}'.");
            }

            return value;
        }
    }

    /// <summary>
    /// The contents of a scenario file.
    /// </summary>
    public sealed class ScenarioSpec
    {
        public string Name { get; set; }
        public bool StopOnManualInput { get; set; }
        public bool AllowInvincible { get; set; }
        public List<StepSpec> Steps { get; set; } = new List<StepSpec>();
    }
}
