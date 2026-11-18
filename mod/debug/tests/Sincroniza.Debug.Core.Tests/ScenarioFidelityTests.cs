using System.Linq;
using Xunit;

namespace Sincroniza.Debug.Core.Tests
{
    public class ScenarioFidelityTests
    {
        private sealed class ForcedStep : IStep, IForcedStep
        {
            public string Description => "forced";
            public void Start() { }
            public StepResult Poll() => StepResult.Succeeded();
        }

        private static ScenarioRunner Runner(string violation, params ScheduledStep[] steps) =>
            new ScenarioRunner(steps, () => 0, () => violation);

        [Fact]
        public void A_failed_setup_is_inconclusive_rather_than_a_failure()
        {
            var runner = Runner(null, new ScheduledStep(new FakeStep("setup", StepResult.Failed("no room")), phase: StepPhase.Arrange));
            runner.Tick();
            Assert.True(runner.Inconclusive); Assert.False(runner.Failed); Assert.True(runner.IsFinished);
            Assert.Contains("Result: INCONCLUSIVE", ReportFormatter.Format("case", runner, 1));
        }

        [Fact]
        public void A_failed_action_stays_a_failure()
        {
            var runner = Runner(null, new ScheduledStep(new FakeStep("act", StepResult.Failed("wrong")), phase: StepPhase.Act));
            runner.Tick();
            Assert.True(runner.Failed); Assert.False(runner.Inconclusive);
        }

        [Fact]
        public void A_guard_violation_during_an_action_overrides_its_success()
        {
            var later = new FakeStep("later");
            var runner = Runner("inside terrain",
                new ScheduledStep(new FakeStep("act", StepResult.Succeeded()), phase: StepPhase.Act), new ScheduledStep(later));
            runner.Tick(); runner.Tick();
            Assert.True(runner.Inconclusive); Assert.Equal(0, later.Starts);
            Assert.Contains("inside terrain", runner.Records.Single().Result.Message);
        }

        [Fact]
        public void The_guard_does_not_judge_setup_steps()
        {
            var runner = Runner("kinematic", new ScheduledStep(new FakeStep("setup", StepResult.Succeeded()), phase: StepPhase.Arrange));
            runner.Tick();
            Assert.False(runner.Inconclusive);
        }

        [Fact]
        public void A_known_failure_stops_a_waiting_step_at_once()
        {
            string reason = null;
            var later = new FakeStep("later");
            var runner = new ScenarioRunner(new[] {
                new ScheduledStep(new FakeStep("fight", StepResult.Running), timeoutSeconds: 420, phase: StepPhase.Act), new ScheduledStep(later),
            }, () => 0, abort: () => reason);
            runner.Tick();
            Assert.False(runner.IsFinished);
            reason = "boss stuck";
            runner.Tick();
            Assert.True(runner.Failed); Assert.Equal(0, later.Starts);
            Assert.Contains("stopped early: boss stuck", runner.Records.Single().Result.Message);
        }

        [Fact]
        public void Fidelity_follows_the_action_steps()
        {
            Assert.Equal("undeclared", Runner(null, new ScheduledStep(new ForcedStep())).Fidelity);
            Assert.Equal("native", Runner(null, new ScheduledStep(new ForcedStep(), phase: StepPhase.Arrange),
                new ScheduledStep(new FakeStep("act"), phase: StepPhase.Act)).Fidelity);
            Assert.Equal("forced", Runner(null, new ScheduledStep(new ForcedStep(), phase: StepPhase.Act)).Fidelity);
        }
    }
}
