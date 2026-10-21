using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Steam;

namespace Sincroniza.Installer.Core.Inspection
{
    /// <summary>
    /// Inspection only reads; nothing on disk changes until the user starts the installation.
    /// </summary>
    public sealed class Diagnostician
    {
        private readonly FactsCollector _collector;
        private readonly StateResolver _resolver;
        private readonly ActionPlanner _planner;

        public Diagnostician(FactsCollector collector, StateResolver resolver, ActionPlanner planner)
        {
            _collector = collector;
            _resolver = resolver;
            _planner = planner;
        }

        public Diagnosis Diagnose(string gameFolder, bool reinstall = false) =>
            Evaluate(_collector.Collect(new GamePaths(gameFolder)), reinstall);

        /// <summary>
        /// Reading the disk hashes every Modding API file, which takes seconds; switching to a reinstall
        /// only changes the plan, so the facts already read are reused.
        /// </summary>
        public Diagnosis Replan(Diagnosis previous, bool reinstall) => Evaluate(previous.Facts, reinstall);

        private Diagnosis Evaluate(InstallationFacts facts, bool reinstall)
        {
            var (state, situation, blockSteps) = _resolver.Resolve(facts);
            var canInstall = blockSteps.Count == 0 && state != InstallState.E0NotFound;
            var actions = canInstall ? _planner.Plan(facts, reinstall) : new PlannedAction[0];
            return new Diagnosis(facts, state, situation, blockSteps, actions);
        }
    }
}
