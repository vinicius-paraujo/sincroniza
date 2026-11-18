namespace Sincroniza.Debug.Core
{
    /// <summary>
    /// One action or check in a scenario. Steps are polled every frame until they succeed or fail,
    /// so a step that waits for the game never blocks the frame.
    /// </summary>
    public interface IStep
    {
        /// <summary>A short description for the report, such as "go to scene Town".</summary>
        string Description { get; }

        /// <summary>Called once, on the first frame the step runs.</summary>
        void Start();

        StepResult Poll();
    }
}
