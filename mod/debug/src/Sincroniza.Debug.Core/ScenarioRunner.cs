using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Debug.Core
{
    /// <summary>
    /// Runs the steps of a scenario in order. Each step has a time limit, so a scenario always ends,
    /// and the first failure stops the run.
    /// </summary>
    public sealed class ScenarioRunner
    {
        private readonly IReadOnlyList<ScheduledStep> _steps;
        private readonly Func<double> _clock;
        private readonly Func<string> _guard;
        private readonly Func<string> _abort;
        private readonly List<StepRecord> _records = new List<StepRecord>();
        private int _current;
        private bool _started;
        private double _startedAt;

        /// <param name="clock">Seconds since an arbitrary origin, read once per tick.</param>
        /// <param name="guard">Says why the game is not in a state a player could reach, or returns null.</param>
        /// <param name="abort">Says why the run must stop at once as a failure, such as a fight stuck for good, or returns null.</param>
        public ScenarioRunner(IReadOnlyList<ScheduledStep> steps, Func<double> clock, Func<string> guard = null, Func<string> abort = null)
        {
            _steps = steps ?? throw new ArgumentNullException(nameof(steps));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _guard = guard;
            _abort = abort;
        }

        public bool IsFinished => Failed || Inconclusive || _current >= _steps.Count;

        public bool Failed { get; private set; }
        public bool Cancelled { get; private set; }
        public bool Inconclusive { get; private set; }

        /// <summary>Undeclared until a scenario marks its Act steps; forced when any of them overrides the game.</summary>
        public string Fidelity
        {
            get
            {
                var acts = _steps.Where(s => s.Phase == StepPhase.Act).ToList();
                return acts.Count == 0 ? "undeclared" : acts.Any(s => s.Step is IForcedStep) ? "forced" : "native";
            }
        }

        public int ForcedSteps => _steps.Count(s => s.Step is IForcedStep);

        public IReadOnlyList<StepRecord> Records => _records;

        public void Cancel(string reason)
        {
            if (IsFinished) return;
            _records.Add(new StepRecord(_steps[_current].Step.Description, StepResult.Failed(reason), _started ? _clock() - _startedAt : 0));
            if (_started && _steps[_current].Step is IDisposable owned) owned.Dispose();
            Cancelled = true;
            Failed = true;
        }

        public void Tick()
        {
            if (IsFinished)
            {
                return;
            }

            var scheduled = _steps[_current];
            var now = _clock();
            StepResult result;
            try
            {
                if (!_started)
                {
                    _started = true;
                    _startedAt = now;
                    scheduled.Step.Start();
                }
                result = scheduled.Step.Poll();
            }
            catch (Exception error)
            {
                // An interoperability failure must still produce a report and let the unattended game close.
                result = StepResult.Failed((error.InnerException ?? error).ToString());
            }

            var elapsed = now - _startedAt;
            // Waiting out a step's time limit after the outcome is already known only costs time.
            var aborted = result.State == StepState.Running ? _abort?.Invoke() : null;
            if (aborted != null) result = StepResult.Failed("stopped early: " + aborted);
            if (result.State == StepState.Running && elapsed > scheduled.TimeoutSeconds)
            {
                var waitingFor = string.IsNullOrEmpty(result.Message) ? string.Empty : $" ({result.Message})";
                result = StepResult.Failed($"timed out after {scheduled.TimeoutSeconds:0.#} s{waitingFor}");
            }

            // A forced step breaks the guard on purpose, and its scenario is already reported as forced.
            var violation = scheduled.Phase == StepPhase.Act && !(scheduled.Step is IForcedStep) ? _guard?.Invoke() : null;
            if (violation != null)
            {
                result = StepResult.Inconclusive("invalid game state: " + violation);
            }
            else if (result.State == StepState.Failed && scheduled.Phase == StepPhase.Arrange)
            {
                result = StepResult.Inconclusive("setup failed: " + result.Message);
            }

            if (result.State == StepState.Running)
            {
                return;
            }

            if (scheduled.Step is IDisposable owned) owned.Dispose();
            _records.Add(new StepRecord(scheduled.Step.Description, result, elapsed, scheduled.Phase));
            Failed = result.State == StepState.Failed;
            Inconclusive = result.State == StepState.Inconclusive;
            _current++;
            _started = false;
        }
    }
}
