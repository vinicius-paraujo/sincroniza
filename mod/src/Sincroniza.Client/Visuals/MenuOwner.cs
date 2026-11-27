using System;
using System.Linq;
using GlobalEnums;
using Sincroniza.Client.Localization;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Visuals;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// Owns the visuals menu. Each frame it checks that the button and the screen belong to the current interface and
/// installs them again when the game rebuilds it; the transitions follow <see cref="MenuLifecycle"/>.
/// </summary>
internal sealed class MenuOwner : IVisualOwner
{
    private readonly MenuLifecycle _state = new MenuLifecycle();
    private readonly FailureCounter _installFailures = new FailureCounter();
    private readonly PauseEntry _pause;
    private readonly ScreenHolder _screens;
    private readonly VisualSheets _sheets;
    private readonly VisualSettings _settings;
    private readonly Localizer _texts;
    private readonly VisualTrace _trace;
    private readonly Action<byte> _choose;
    private readonly Action<Action> _guard;

    /// <param name="choose">Applies and announces a confirmed skin.</param>
    /// <param name="guard">Runs a menu event, such as a click, inside the visuals' boundary with the game.</param>
    public MenuOwner(VisualSheets sheets, VisualSettings settings, Localizer texts, VisualTrace trace, Action<byte> choose, Action<Action> guard)
    {
        _sheets = sheets;
        _settings = settings;
        _texts = texts;
        _trace = trace;
        _choose = choose;
        _guard = guard;
        _pause = new PauseEntry(texts);
        _screens = new ScreenHolder(trace);
    }

    public string Name => "menu";

    public string StateName => _state.State.ToString();

    /// <summary>The open screen of the current interface, for the development scenarios.</summary>
    public object OpenView => _state.State == MenuState.Open ? _screens.Held(UI()) : null;

    public void Tick()
    {
        UIManager ui = UI();
        MenuScreen pause = LiveObject.Exists(ui) ? ui.pauseMenuScreen : null;
        if (_state.State == MenuState.NoPause)
        {
            if (LiveObject.Exists(pause) && LiveObject.Exists(pause.controls) && ui.menuState == MainMenuState.PAUSE_MENU) Install(pause);
            return;
        }
        if (!_pause.IsInstalledIn(pause))
        {
            Do(_state.Handle(MenuEvent.PauseLost));
            _trace.InterfaceChanged();
            return;
        }
        _pause.Refresh();
        if (_state.State == MenuState.Open) TickOpen(ui);
    }

    /// <summary>The player chose Visuals in the pause menu.</summary>
    public void Open() => Do(_state.Handle(MenuEvent.OpenRequested));

    public void Reset()
    {
        Do(_state.Handle(MenuEvent.Failure));
        _screens.Discard();
    }

    private void Install(MenuScreen pause)
    {
        Do(_state.Handle(MenuEvent.PauseAvailable));
        string failure = _pause.TryInstall(pause, () => _guard(Open));
        if (failure == null)
        {
            _state.Handle(MenuEvent.Installed);
            _trace.Installed();
            return;
        }
        _state.Handle(MenuEvent.AssemblyFailed);
        int total = _installFailures.Record("install", failure);
        if (total >= 0) _trace.InstallFailed(failure, total);
    }

    private void TickOpen(UIManager ui)
    {
        VisualMenuView view = _screens.Held(ui);
        if (view == null || ui.menuState != MainMenuState.DYNAMIC_MENU || !view.Screen.gameObject.activeInHierarchy)
        {
            Do(_state.Handle(MenuEvent.Closed));
            return;
        }
        VisualMenuView.Fit(view.Screen);
        if (view.Dialog.IsOpen) return;
        // Left and right on a family row pick the variant, from the keyboard or a controller.
        HeroActions actions = LiveObject.Exists(InputHandler.Instance) ? InputHandler.Instance.inputActions : null;
        EventSystem events = EventSystem.current;
        if (actions != null && LiveObject.Exists(events) && events.currentSelectedGameObject == view.RowOf(view.Browsed).gameObject)
        {
            if (actions.left.WasPressed) view.Cycle(-1);
            else if (actions.right.WasPressed) view.Cycle(1);
        }
        // The menu's own shortcut for the author's source; controllers reach the same button by navigation.
        if (view.BrowsingCommunity && Input.GetKeyDown(KeyCode.F)) ShowSource(view, view.Browsed);
    }

    private void Do(MenuAction action)
    {
        switch (action)
        {
            case MenuAction.ShowScreen:
                ShowScreen();
                break;
            case MenuAction.DiscardAssembly:
            case MenuAction.ForgetPause:
                _pause.Undo();
                break;
            case MenuAction.ReturnToNativePause:
                UIManager ui = UI();
                if (LiveObject.Exists(ui) && ui.menuState == MainMenuState.DYNAMIC_MENU) ui.UILeaveDynamicMenu(ui.pauseMenuScreen, MainMenuState.PAUSE_MENU);
                _pause.Undo();
                break;
        }
    }

    private void ShowScreen()
    {
        UIManager ui = UI();
        VisualMenuView view = _screens.Current(ui, Build);
        byte selected = _sheets.Resolve(_settings.Selected);
        view.Refresh(selected);
        view.Browse(selected);
        view.Highlight(selected);
        bool notice = !_settings.CommunityNoticeSeen && _sheets.Available.Any(_sheets.IsCommunity);
        // The menu selects its default highlight when the transition ends, so the notice must be that highlight.
        if (notice) view.Screen.defaultHighlight = view.Dialog.Primary;
        ui.UIGoToDynamicMenu(view.Screen);
        if (notice) ShowNotice(view);
    }

    private VisualMenuView Build()
    {
        VisualMenuView view = null;
        // The screen's buttons are game events too; they run inside the boundary like a frame does.
        view = new VisualMenuView(_sheets, _texts,
            visual => _guard(() => view.Browse(visual)),
            visual => _guard(() => Confirm(view, visual)),
            visual => _guard(() => ShowSource(view, visual)),
            () => _guard(Back));
        return view;
    }

    private void Confirm(VisualMenuView view, byte visual)
    {
        _choose(visual);
        view.Refresh(_sheets.Resolve(_settings.Selected));
        view.Flash();
    }

    private void ShowNotice(VisualMenuView view)
    {
        view.Dialog.Show(_texts.Get("visuals.notice.title"), _texts.Get("visuals.notice.body"), Community.DiscordLabel,
            _texts.Get("visuals.notice.ok"), Seen,
            _texts.Get("visuals.notice.discord"), () => { Seen(); Application.OpenURL(Community.DiscordUrl); },
            () => Reselect(view));
    }

    private void Seen() => _settings.CommunityNoticeSeen = true;

    private void ShowSource(VisualMenuView view, byte visual)
    {
        SkinManifest manifest = _sheets.Manifest(visual);
        if (manifest == null) return;
        string name = manifest.NameIn(GameLanguage.Current());
        string body = _texts.Get(manifest.PublishedOnDiscord ? "visuals.sourceDialog.discord" : "visuals.sourceDialog.web", name, manifest.Author);
        view.Dialog.Show(_texts.Get("visuals.sourceDialog.title"), body, null,
            _texts.Get("visuals.sourceDialog.open"), () => Application.OpenURL(manifest.Source),
            _texts.Get("visuals.back"), null, () => Reselect(view));
    }

    private static void Reselect(VisualMenuView view)
    {
        view.Highlight(view.Browsed);
        EventSystem events = EventSystem.current;
        if (LiveObject.Exists(events)) events.SetSelectedGameObject(view.RowOf(view.Browsed).gameObject);
    }

    private void Back()
    {
        UIManager ui = UI();
        ui.UILeaveDynamicMenu(ui.pauseMenuScreen, MainMenuState.PAUSE_MENU);
        Do(_state.Handle(MenuEvent.Closed));
    }

    private static UIManager UI() => LiveObject.Exists(UIManager.instance) ? UIManager.instance : null;
}
