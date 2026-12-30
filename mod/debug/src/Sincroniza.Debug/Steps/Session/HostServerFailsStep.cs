using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Hosts from HKMP's menu with a save slot when hosting is expected to fail. Succeeds once hosting is back to idle
/// with the expected reason, and fails if the save ever loaded: the game must only load with the server open and
/// the local client connected.
/// </summary>
public sealed class HostServerFailsStep : IStep
{
    private readonly int _slot;
    private readonly string _username;
    private readonly string _reason;
    private HkmpMenu _menu;
    private bool _loading;
    private bool _left;
    private string _failureBefore;

    public HostServerFailsStep(int slot, string username, string reason)
    {
        _slot = slot;
        _username = username;
        _reason = reason;
    }

    public string Description => $"host as {_username} with save slot {_slot} and expect it to fail with {_reason}";

    public void Start()
    {
        _menu = HkmpMenu.Find();
        _menu.SetHostChoices(balanceByRoom: false);
        GameManager.instance.gameConfig.disableSaveGame = true;
        _failureBefore = HkmpMenu.Hosting.LastFailure;
        _menu.PressHost(_username);
    }

    public StepResult Poll()
    {
        if (Game.InGame) return StepResult.Failed($"the save loaded although hosting failed, in {Game.Scene}");

        if (!_loading && UIManager.instance.menuState == GlobalEnums.MainMenuState.SAVE_PROFILES)
        {
            _loading = true;
            GameManager.instance.LoadGameFromUI(_slot);
        }

        (string state, string lastFailure) = HkmpMenu.Hosting;
        // Hosting may run its whole course between two frames, so a new reason counts as having left idle too.
        if (state != "Idle" || (_loading && lastFailure != _failureBefore)) _left = true;
        if (!_left || state != "Idle") return StepResult.Waiting($"hosting {state}, {Game.Describe()}");
        if (lastFailure != _reason) return StepResult.Failed($"hosting ended with {lastFailure}");
        if (_menu.Connected) return StepResult.Failed("the local client is still connected");

        return StepResult.Succeeded($"hosting ended with {lastFailure}, still in {Game.Scene}");
    }
}
