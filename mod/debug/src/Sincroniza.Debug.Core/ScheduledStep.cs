namespace Sincroniza.Debug.Core
{
    /// <summary>
    /// A step together with how long it may take before the scenario fails.
    /// </summary>
    public sealed class ScheduledStep
    {
        public const double DefaultTimeoutSeconds = 30;

        public ScheduledStep(IStep step, double timeoutSeconds = DefaultTimeoutSeconds, StepPhase phase = StepPhase.Undeclared)
        {
            Step = step;
            TimeoutSeconds = timeoutSeconds;
            Phase = phase;
        }

        public IStep Step { get; }
        public double TimeoutSeconds { get; }
        public StepPhase Phase { get; }
    }
}
