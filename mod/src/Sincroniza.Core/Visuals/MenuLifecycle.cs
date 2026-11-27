namespace Sincroniza.Core.Visuals;

/// <summary>Where the visuals menu stands in the pause menu of the current interface.</summary>
public enum MenuState
{
    NoPause,
    Installing,
    Installed,
    Open,
}

public enum MenuEvent
{
    /// <summary>The current interface has a pause menu without the visuals button.</summary>
    PauseAvailable,
    /// <summary>The button was attached to the pause menu.</summary>
    Installed,
    /// <summary>The button could not be assembled; nothing was attached.</summary>
    AssemblyFailed,
    /// <summary>The pause menu holding the button no longer exists or no longer belongs to the interface.</summary>
    PauseLost,
    /// <summary>The player chose Visuals in the pause menu.</summary>
    OpenRequested,
    /// <summary>The player went back from the visuals menu to the pause menu.</summary>
    Closed,
    /// <summary>An exception escaped the menu's work.</summary>
    Failure,
}

public enum MenuAction
{
    None,
    Install,
    DiscardAssembly,
    ShowScreen,
    ReturnToPause,
    ForgetPause,
    /// <summary>Leaves the visuals screen for the game's own pause menu, then forgets the pause.</summary>
    ReturnToNativePause,
}

/// <summary>
/// The visuals menu's state machine. Every path ends in <see cref="MenuState.NoPause"/>, which installs again as soon
/// as a pause menu exists, so the button never stays missing after a failure or a new interface.
/// </summary>
public sealed class MenuLifecycle
{
    public MenuState State { get; private set; } = MenuState.NoPause;

    public MenuAction Handle(MenuEvent happened)
    {
        switch (State)
        {
            case MenuState.NoPause:
                return happened == MenuEvent.PauseAvailable ? Go(MenuState.Installing, MenuAction.Install) : MenuAction.None;
            case MenuState.Installing:
                switch (happened)
                {
                    case MenuEvent.Installed: return Go(MenuState.Installed, MenuAction.None);
                    case MenuEvent.AssemblyFailed: return Go(MenuState.NoPause, MenuAction.None);
                    case MenuEvent.Failure: return Go(MenuState.NoPause, MenuAction.DiscardAssembly);
                    default: return MenuAction.None;
                }
            case MenuState.Installed:
                switch (happened)
                {
                    case MenuEvent.OpenRequested: return Go(MenuState.Open, MenuAction.ShowScreen);
                    case MenuEvent.PauseLost:
                    case MenuEvent.Failure: return Go(MenuState.NoPause, MenuAction.ForgetPause);
                    default: return MenuAction.None;
                }
            default:
                switch (happened)
                {
                    case MenuEvent.Closed: return Go(MenuState.Installed, MenuAction.ReturnToPause);
                    case MenuEvent.PauseLost: return Go(MenuState.NoPause, MenuAction.ForgetPause);
                    case MenuEvent.Failure: return Go(MenuState.NoPause, MenuAction.ReturnToNativePause);
                    default: return MenuAction.None;
                }
        }
    }

    private MenuAction Go(MenuState next, MenuAction action)
    {
        State = next;
        return action;
    }
}
