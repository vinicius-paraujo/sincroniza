namespace Sincroniza.Debug.Core
{
    public enum StepState
    {
        Running,
        Succeeded,
        Failed,
        Inconclusive,
    }

    /// <summary>
    /// The outcome of polling a step. A message explains a failure or records what a step observed.
    /// </summary>
    public sealed class StepResult
    {
        public static readonly StepResult Running = new StepResult(StepState.Running, null);

        private StepResult(StepState state, string message)
        {
            State = state;
            Message = message;
        }

        public StepState State { get; }
        public string Message { get; }

        /// <summary>Still running; the message says what the step is waiting for, in case it times out.</summary>
        public static StepResult Waiting(string message) => new StepResult(StepState.Running, message);

        public static StepResult Succeeded(string message = null) => new StepResult(StepState.Succeeded, message);
        public static StepResult Failed(string message) => new StepResult(StepState.Failed, message);

        /// <summary>The run ended without exercising what it was meant to verify, so it proves nothing either way.</summary>
        public static StepResult Inconclusive(string message) => new StepResult(StepState.Inconclusive, message);
    }
}
