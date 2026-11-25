using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Leaves the session as quitting to the menu does: HKMP is told the player leaves before the game returns to the
/// menu, so hosting and the connection end through their own paths. Stopping the server from outside instead leaves
/// hosting waiting for a stop it already missed, and the next host request is ignored.
/// </summary>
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
            if (_host) HostReadySignal.Clear();
            HkmpMenu.Find().Leave();
            if (!Game.AtMainMenu) GameManager.instance.StartCoroutine(
                GameManager.instance.ReturnToMainMenu(GameManager.ReturnToMainMenuSaveModes.DontSave));
            _started = true;
        }
        return Game.AtMainMenu && !HkmpMenu.Find().Connected ? StepResult.Succeeded("session reset; process retained")
            : StepResult.Waiting(Game.Describe());
    }
}
