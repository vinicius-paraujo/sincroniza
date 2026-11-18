using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    public sealed class LeaveWorldStep : IStep
    {
        public string Description => "leave the world for the main menu without saving";
        public void Start()
        {
            HkmpMenu.Find().ClientManager.Disconnect();
            var game = GameManager.instance;
            game.StartCoroutine(game.ReturnToMainMenu(GameManager.ReturnToMainMenuSaveModes.DontSave));
        }
        public StepResult Poll() => Game.AtMainMenu ? StepResult.Succeeded() : StepResult.Waiting(Game.Describe());
    }
}
