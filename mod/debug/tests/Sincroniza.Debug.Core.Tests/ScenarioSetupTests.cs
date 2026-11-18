using System.Collections.Generic;
using Xunit;

namespace Sincroniza.Debug.Core.Tests
{
    public class ScenarioSetupTests
    {
        [Theory]
        [InlineData(new[] { "--sincroniza-scenario=C:\\s\\load.json" }, "C:\\s\\load.json")]
        [InlineData(new[] { "-popupwindow", "--sincroniza-scenario", "\"C:\\my s\\load.json\"" }, "C:\\my s\\load.json")]
        public void Finds_the_scenario_path(string[] args, string expected)
        {
            Assert.True(ScenarioArguments.TryFind(args, out var path));
            Assert.Equal(expected, path);
        }

        public static IEnumerable<object[]> ArgumentsWithoutScenario()
        {
            yield return new object[] { new string[0] };
            yield return new object[] { new[] { "--sincroniza-scenario" } };
            yield return new object[] { new[] { "--sincroniza-scenario=" } };
        }

        [Theory]
        [MemberData(nameof(ArgumentsWithoutScenario))]
        public void Stays_idle_without_a_scenario(string[] args)
        {
            Assert.False(ScenarioArguments.TryFind(args, out _));
        }

        [Fact]
        public void Builds_known_actions_with_their_time_limits()
        {
            var catalog = new StepCatalog().Add("noop", spec => new FakeStep(spec.Action));
            var scenario = new ScenarioSpec
            {
                Steps = new List<StepSpec> {
                    new StepSpec { Action = "noop" },
                    new StepSpec { Action = "NOOP", TimeoutSeconds = 3 },
                },
            };

            var steps = catalog.Build(scenario);

            Assert.Equal(ScheduledStep.DefaultTimeoutSeconds, steps[0].TimeoutSeconds);
            Assert.Equal(3, steps[1].TimeoutSeconds);
        }

        [Fact]
        public void An_unknown_action_fails_before_the_run()
        {
            var catalog = new StepCatalog().Add("noop", spec => new FakeStep(spec.Action));
            var scenario = new ScenarioSpec { Steps = new List<StepSpec> { new StepSpec { Action = "fly" } } };

            var error = Assert.Throws<ScenarioException>(() => catalog.Build(scenario));
            Assert.Contains("fly", error.Message);
            Assert.Contains("noop", error.Message);
        }

        [Fact]
        public void An_empty_scenario_is_rejected()
        {
            Assert.Throws<ScenarioException>(() => new StepCatalog().Build(new ScenarioSpec()));
        }

        [Fact]
        public void A_missing_argument_names_the_step_and_the_argument()
        {
            var spec = new StepSpec { Action = "goToScene" };
            var error = Assert.Throws<ScenarioException>(() => spec.Arg("scene"));
            Assert.Contains("goToScene", error.Message);
            Assert.Contains("scene", error.Message);
        }

        [Fact]
        public void Wait_step_succeeds_after_its_time()
        {
            var now = 0.0;
            var wait = new WaitStep(2, () => now);
            wait.Start();
            Assert.Equal(StepState.Running, wait.Poll().State);
            now = 2;
            Assert.Equal(StepState.Succeeded, wait.Poll().State);
        }

        [Fact]
        public void Report_lists_each_step_with_its_outcome()
        {
            var now = 0.0;
            var runner = new ScenarioRunner(new[] {
                new ScheduledStep(new FakeStep("load", StepResult.Succeeded())),
                new ScheduledStep(new FakeStep("go", StepResult.Failed("no gate"))),
            }, () => now);
            runner.Tick();
            runner.Tick();

            var lines = ReportFormatter.Format("smoke", runner, 2);

            Assert.Equal("Result: FAILED", lines[1]);
            Assert.Contains(lines, line => line.Contains("[ok] load"));
            Assert.Contains(lines, line => line.Contains("[FAIL] go") && line.EndsWith("- no gate"));
        }
    }
}
