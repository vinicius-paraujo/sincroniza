using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Debug.Core
{
    /// <summary>
    /// Maps action names in scenario files to the code that builds each step. The game-side steps are
    /// registered by the mod, so this catalog stays testable without the game.
    /// </summary>
    public sealed class StepCatalog
    {
        private readonly Dictionary<string, Func<StepSpec, IStep>> _builders =
            new Dictionary<string, Func<StepSpec, IStep>>(StringComparer.OrdinalIgnoreCase);

        public StepCatalog Add(string action, Func<StepSpec, IStep> builder)
        {
            _builders[action] = builder;
            return this;
        }

        /// <summary>
        /// Builds every step before the run starts, so a mistake in the file fails at once instead of midway.
        /// </summary>
        private static StepPhase Phase(StepSpec spec)
        {
            switch (spec.Phase)
            {
                case null: return StepPhase.Undeclared;
                case "arrange": return StepPhase.Arrange;
                case "act": return StepPhase.Act;
                default: throw new ScenarioException($"Step '{spec.Action}' has the unknown phase '{spec.Phase}'.");
            }
        }

        public IReadOnlyList<ScheduledStep> Build(ScenarioSpec scenario)
        {
            if (scenario?.Steps == null || scenario.Steps.Count == 0)
            {
                throw new ScenarioException("The scenario has no steps.");
            }

            return scenario.Steps.Select(spec =>
            {
                if (spec.Action == null || !_builders.TryGetValue(spec.Action, out var build))
                {
                    throw new ScenarioException(
                        $"Unknown action '{spec.Action}'. Known actions: {string.Join(", ", _builders.Keys.OrderBy(k => k))}.");
                }

                return new ScheduledStep(build(spec), spec.TimeoutSeconds ?? ScheduledStep.DefaultTimeoutSeconds, Phase(spec));
            }).ToList();
        }
    }
}
