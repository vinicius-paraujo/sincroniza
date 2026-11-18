using System;
using System.Globalization;

namespace Sincroniza.Debug.Core
{
    /// <summary>
    /// Waits a fixed time, for example to let a room settle before a screenshot.
    /// </summary>
    public sealed class WaitStep : IStep
    {
        private readonly double _seconds;
        private readonly Func<double> _clock;
        private double _until;

        public WaitStep(double seconds, Func<double> clock)
        {
            _seconds = seconds;
            _clock = clock;
        }

        public string Description => string.Format(CultureInfo.InvariantCulture, "wait {0:0.##} s", _seconds);

        public void Start() => _until = _clock() + _seconds;

        public StepResult Poll() => _clock() >= _until ? StepResult.Succeeded() : StepResult.Running;
    }
}
