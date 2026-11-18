using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    public sealed class ResetSessionStep : IStep
    {
        private readonly bool _host;
        private bool _started;
        public ResetSessionStep(bool host) { _host = host; }
        public string Description => "disconnect and return to the main menu without saving";
        public void Start() { }
        public StepResult Poll()
        {
            if (GameManager.instance == null || UIManager.instance == null) return StepResult.Waiting("waiting for game managers");
            if (!_started)
            {
                var menu = HkmpMenu.Find();
                menu.ClientManager.Disconnect();
                if (_host) { HostReadySignal.Clear(); menu.StopHostedServer(); }
                if (!Game.AtMainMenu) GameManager.instance.StartCoroutine(
                    GameManager.instance.ReturnToMainMenu(GameManager.ReturnToMainMenuSaveModes.DontSave));
                _started = true;
            }
            return Game.AtMainMenu && !HkmpMenu.Find().Connected ? StepResult.Succeeded("session reset; process retained")
                : StepResult.Waiting(Game.Describe());
        }
    }
}
