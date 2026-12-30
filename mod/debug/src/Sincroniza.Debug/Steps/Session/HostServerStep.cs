using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Hosts a server from HKMP's menu on the port in its settings and loads a save slot, which is what
/// starts the server. Succeeds once the host is connected to its own server and in the room. Saving and
/// damage between players are switched off first, so a scenario never changes the test save and a test
/// fight does not depend on the last host's choice.
/// </summary>
public sealed class HostServerStep : IStep
{
    private readonly int _slot;
    private readonly string _username;
    private readonly bool _newGame;
    private readonly string _port;
    private readonly bool _byRoom;
    private readonly bool _keepChoices;
    private HkmpMenu _menu;
    private bool _loading;

    /// <param name="newGame">Starts a new game in the slot instead of loading it; saving stays off, so the
    /// slot's file is never replaced.</param>
    /// <param name="port">The port to type, for settings that hold none; otherwise the menu's own is kept.</param>
    /// <param name="byRoom">Balances fights for the players in their room instead of everyone connected.</param>
    /// <param name="keepChoices">Hosts with what chooseHosting pressed in the menu.</param>
    public HostServerStep(int slot, string username, bool newGame = false, string port = null, bool byRoom = false,
        bool keepChoices = false)
    {
        _slot = slot;
        _username = username;
        _newGame = newGame;
        _port = port;
        _byRoom = byRoom;
        _keepChoices = keepChoices;
    }

    public string Description => $"host a server as {_username} with {(_newGame ? "a new game in" : "save")} slot {_slot}";

    public void Start()
    {
        _menu = HkmpMenu.Find();
        HostReadySignal.Clear();
        if (!_keepChoices) _menu.SetHostChoices(_byRoom);
        GameManager.instance.gameConfig.disableSaveGame = true;
        _menu.PressHost(_username, _port);
    }

    public StepResult Poll()
    {
        // HKMP only starts the server when a slot is loaded from the save selection it opens.
        if (!_loading && UIManager.instance.menuState == GlobalEnums.MainMenuState.SAVE_PROFILES)
        {
            _loading = true;
            if (_newGame)
            {
                GameManager.instance.profileID = _slot;
                GameManager.instance.StartNewGame(false, false);
            }
            else
            {
                GameManager.instance.LoadGameFromUI(_slot);
            }
        }

        if (!Game.InGame || !_menu.Connected)
        {
            return StepResult.Waiting($"{Game.Describe()}, client {_menu.Status}");
        }

        HostReadySignal.Raise();
        return StepResult.Succeeded($"hosting in {Game.Scene}");
    }
}
