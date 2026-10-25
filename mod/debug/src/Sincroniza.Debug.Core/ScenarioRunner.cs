using System;
using System.Collections.Generic;

namespace Sincroniza.Debug.Core {
    /// <summary>
    /// Runs the steps of a scenario in order. Each step has a time limit, so a scenario always ends,
    /// and the first failure stops the run.
    /// </summary>
    public sealed class ScenarioRunner {
        private readonly IReadOnlyList<ScheduledStep> _steps;
        private readonly Func<double> _clock;
        private readonly List<StepRecord> _records = new List<StepRecord>();
        private int _current;
        private bool _started;
        private double _startedAt;

        /// <param name="clock">Seconds since an arbitrary origin, read once per tick.</param>
        public ScenarioRunner(IReadOnlyList<ScheduledStep> steps, Func<double> clock) {
            _steps = steps ?? throw new ArgumentNullException(nameof(steps));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        public bool IsFinished => Failed || _current >= _steps.Count;

        public bool Failed { get; private set; }
        public bool Cancelled { get; private set; }

        public IReadOnlyList<StepRecord> Records => _records;

        public void Cancel(string reason) {
            if (IsFinished) return;
            _records.Add(new StepRecord(_steps[_current].Step.Description, StepResult.Failed(reason), _started ? _clock() - _startedAt : 0));
            if (_started && _steps[_current].Step is IDisposable owned) owned.Dispose();
            Cancelled = true;
            Failed = true;
        }

        public void Tick() {
            if (IsFinished) {
                return;
            }

            var scheduled = _steps[_current];
            var now = _clock();
            StepResult result;
            try {
                if (!_started) {
                    _started = true;
                    _startedAt = now;
                    scheduled.Step.Start();
                }
                result = scheduled.Step.Poll();
            } catch (Exception error) {
                // An interoperability failure must still produce a report and let the unattended game close.
                result = StepResult.Failed($"{error.GetType().Name}: {error.Message}");
            }

            var elapsed = now - _startedAt;
            if (result.State == StepState.Running && elapsed > scheduled.TimeoutSeconds) {
                var waitingFor = string.IsNullOrEmpty(result.Message) ? string.Empty : $" ({result.Message})";
                result = StepResult.Failed($"timed out after {scheduled.TimeoutSeconds:0.#} s{waitingFor}");
            }

            if (result.State == StepState.Running) {
                return;
            }

            if (scheduled.Step is IDisposable owned) owned.Dispose();
            _records.Add(new StepRecord(scheduled.Step.Description, result, elapsed));
            Failed = result.State == StepState.Failed;
            _current++;
            _started = false;
        }
    }
}
