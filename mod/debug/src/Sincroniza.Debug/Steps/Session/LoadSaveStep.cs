using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Loads a save slot the way the menu does and waits until the knight is in the room.
    /// The knight may still be sitting at the bench where the save was made.
    /// Saving is switched off first, so a scenario never changes the test save.
    /// </summary>
    public sealed class LoadSaveStep : IStep
    {
        private readonly int _slot;

        public LoadSaveStep(int slot)
        {
            _slot = slot;
        }

        public string Description => $"load save slot {_slot}";

        public void Start()
        {
            GameManager.instance.gameConfig.disableSaveGame = true;
            GameManager.instance.LoadGameFromUI(_slot);
        }

        public StepResult Poll() =>
            Game.InGame ? StepResult.Succeeded($"in {Game.Scene}") : StepResult.Waiting(Game.Describe());
    }
}
