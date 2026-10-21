namespace Sincroniza.Debug.Core {
    /// <summary>
    /// What happened to one step, as written to the report.
    /// </summary>
    public sealed class StepRecord {
        public StepRecord(string description, StepResult result, double seconds) {
            Description = description;
            Result = result;
            Seconds = seconds;
        }

        public string Description { get; }
        public StepResult Result { get; }
        public double Seconds { get; }
    }
}
