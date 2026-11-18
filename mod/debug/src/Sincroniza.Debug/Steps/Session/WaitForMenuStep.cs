using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Waits until the game reaches the main menu, the point where a save can be loaded.
    /// </summary>
    public sealed class WaitForMenuStep : IStep
    {
        public string Description => "wait for the main menu";

        public void Start()
        {
        }

        public StepResult Poll() => Game.AtMainMenu ? StepResult.Succeeded() : StepResult.Waiting(Game.Describe());
    }
}
