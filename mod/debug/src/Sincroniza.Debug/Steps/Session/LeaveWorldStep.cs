using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

public sealed class LeaveWorldStep : IStep
{
    private readonly bool _stopHosting;

    /// <param name="stopHosting">Also stops the hosted server, as HKMP's stop button does, so the next host starts a new one.</param>
    public LeaveWorldStep(bool stopHosting) => _stopHosting = stopHosting;

    public string Description => _stopHosting ? "stop hosting and leave the world for the main menu without saving" : "leave the world for the main menu without saving";
    public void Start()
    {
        if (_stopHosting) HkmpMenu.Find().Leave();
        else HkmpMenu.Find().ClientManager.Disconnect();
        GameManager game = GameManager.instance;
        game.StartCoroutine(game.ReturnToMainMenu(GameManager.ReturnToMainMenuSaveModes.DontSave));
    }
    public StepResult Poll() => Game.AtMainMenu ? StepResult.Succeeded() : StepResult.Waiting(Game.Describe());
}
