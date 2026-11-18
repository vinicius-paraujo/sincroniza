using System.Linq;
using Xunit;

namespace Sincroniza.Debug.Core.Tests
{
    public class ScenarioRunnerTests
    {
        private double _now;

        private ScenarioRunner Runner(params ScheduledStep[] steps) => new ScenarioRunner(steps, () => _now);

        [Fact]
        public void Cancelling_a_case_preserves_its_progress_and_does_not_execute_later_steps()
        {
            var later = new FakeStep("later");
            var runner = Runner(new ScheduledStep(new FakeStep("waiting")), new ScheduledStep(later));
            runner.Tick(); runner.Cancel("peer case failed"); runner.Tick();
            Assert.True(runner.Cancelled); Assert.True(runner.IsFinished); Assert.Equal(0, later.Starts);
            Assert.Contains("Result: CANCELLED", ReportFormatter.Format("case", runner, 2));
            Assert.Equal("peer case failed", runner.Records.Single().Result.Message);
        }

        [Fact]
        public void Cancellation_restores_resources_owned_by_the_current_step_exactly_once()
        {
            var step = new OwnedStep(false); var runner = Runner(new ScheduledStep(step));
            runner.Tick(); runner.Cancel("manual input"); runner.Cancel("again");
            Assert.Equal(1, step.Disposals);
        }

        [Fact]
        public void Completion_restores_resources_owned_by_the_current_step()
        {
            var step = new OwnedStep(true); var runner = Runner(new ScheduledStep(step));
            runner.Tick(); runner.Tick(); Assert.Equal(1, step.Disposals);
        }

        private sealed class OwnedStep : IStep, System.IDisposable
        {
            private readonly bool _finish; public int Disposals;
            public OwnedStep(bool finish) { _finish = finish; }
            public string Description => "owned fixture";
            public void Start() { }
            public StepResult Poll() => _finish ? StepResult.Succeeded() : StepResult.Running;
            public void Dispose() => Disposals++;
        }

        [Fact]
        public void Runs_steps_in_order_and_finishes()
        {
            var first = new FakeStep("first", StepResult.Running, StepResult.Succeeded());
            var second = new FakeStep("second", StepResult.Succeeded("seen"));
            var runner = Runner(new ScheduledStep(first), new ScheduledStep(second));

            runner.Tick();
            Assert.Equal(0, second.Starts);
            runner.Tick();
            runner.Tick();

            Assert.True(runner.IsFinished);
            Assert.False(runner.Failed);
            Assert.Equal(new[] { "first", "second" }, runner.Records.Select(r => r.Description));
            Assert.Equal("seen", runner.Records[1].Result.Message);
        }

        [Fact]
        public void Each_step_starts_once()
        {
            var step = new FakeStep("slow", StepResult.Running, StepResult.Running, StepResult.Succeeded());
            var runner = Runner(new ScheduledStep(step));

            runner.Tick();
            runner.Tick();
            runner.Tick();

            Assert.Equal(1, step.Starts);
        }

        [Fact]
        public void The_first_failure_stops_the_run()
        {
            var failing = new FakeStep("broken", StepResult.Failed("no hero"));
            var never = new FakeStep("never");
            var runner = Runner(new ScheduledStep(failing), new ScheduledStep(never));

            runner.Tick();
            runner.Tick();

            Assert.True(runner.IsFinished);
            Assert.True(runner.Failed);
            Assert.Equal(0, never.Starts);
            Assert.Equal("no hero", runner.Records.Single().Result.Message);
        }

        [Fact]
        public void A_step_that_runs_too_long_fails()
        {
            var stuck = new FakeStep("stuck");
            var runner = Runner(new ScheduledStep(stuck, timeoutSeconds: 5));

            runner.Tick();
            _now = 4;
            runner.Tick();
            Assert.False(runner.IsFinished);

            _now = 6;
            runner.Tick();

            Assert.True(runner.Failed);
            Assert.Contains("timed out", runner.Records.Single().Result.Message);
        }

        [Fact]
        public void A_timeout_reports_what_the_step_was_waiting_for()
        {
            var stuck = new FakeStep("load", StepResult.Waiting("game state LOADING"));
            var runner = Runner(new ScheduledStep(stuck, timeoutSeconds: 1));

            runner.Tick();
            _now = 2;
            runner.Tick();

            Assert.EndsWith("(game state LOADING)", runner.Records.Single().Result.Message);
        }

        [Fact]
        public void Records_how_long_each_step_took()
        {
            var step = new FakeStep("timed", StepResult.Running, StepResult.Succeeded());
            var runner = Runner(new ScheduledStep(step));

            _now = 10;
            runner.Tick();
            _now = 12.5;
            runner.Tick();

            Assert.Equal(2.5, runner.Records.Single().Seconds, 3);
        }

        [Fact]
        public void Ticking_after_the_end_does_nothing()
        {
            var runner = Runner(new ScheduledStep(new FakeStep("done", StepResult.Succeeded())));
            runner.Tick();
            runner.Tick();
            Assert.Single(runner.Records);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void A_step_exception_records_failure_and_stops_the_unattended_run(bool duringStart)
        {
            var runner = Runner(new ScheduledStep(new ThrowingStep(duringStart)));
            runner.Tick();
            Assert.True(runner.IsFinished);
            Assert.True(runner.Failed);
            Assert.Contains("InvalidOperationException: native action failed", runner.Records.Single().Result.Message);
        }

        private sealed class ThrowingStep : IStep
        {
            private readonly bool _duringStart;
            public ThrowingStep(bool duringStart) { _duringStart = duringStart; }
            public string Description => "throw in a native action";
            public void Start() { if (_duringStart) throw new System.InvalidOperationException("native action failed"); }
            public StepResult Poll() => throw new System.InvalidOperationException("native action failed");
        }
    }
}
