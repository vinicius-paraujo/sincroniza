using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Ends the scenario without closing the game, so a person can play from the prepared state.
    /// Saving stays off, so the test save is still protected.
    /// </summary>
    public sealed class HandOverStep : IStep
    {
        public string Description => "hand the game over to the player";

        public void Start()
        {
            foreach (var trace in UnityEngine.Object.FindObjectsOfType<BenchSeatTrace>()) trace.ReleaseInput();
            if (InputHandler.Instance?.inputActions != null) InputHandler.Instance.inputActions.Enabled = true;
            ScenarioSession.KeepOpen = true;
        }

        public StepResult Poll() => StepResult.Succeeded();
    }
}
