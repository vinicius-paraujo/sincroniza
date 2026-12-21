using System;
using System.Collections.Generic;
using System.Linq;
using GlobalEnums;
using Sincroniza.Client.Localization;
using Sincroniza.Client.Skins;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// Owns the visuals menu. Each frame it checks that the button and the screen belong to the current interface and
/// installs them again when the game rebuilds it; the transitions follow <see cref="MenuLifecycle"/>. Opening the
/// menu asks the site for the catalog again, and the rows follow whatever it answers.
/// </summary>
internal sealed class MenuOwner : IVisualOwner
{
    private readonly MenuLifecycle _state = new MenuLifecycle();
    private readonly FailureCounter _installFailures = new FailureCounter();
    private readonly PauseEntry _pause;
    private readonly ScreenHolder _screens;
    private readonly SkinLibrary _library;
    private readonly ModSettings _settings;
    private readonly Localizer _texts;
    private readonly VisualTrace _trace;
    private readonly Action<SkinChoice> _choose, _chooseHud;
    private readonly HudOwner _hud;
    // The tab shown when the menu opens again: the last one the player saw.
    private MenuTab _tab = MenuTab.Knight;
    private readonly Action<Action> _guard;
    private readonly Func<bool> _inFight;
    private bool _entering;

    /// <param name="choose">Wears and announces a confirmed skin.</param>
    /// <param name="chooseHud">Shows a confirmed HUD.</param>
    /// <param name="guard">Runs a menu event, such as a click, inside the visuals' boundary with the game.</param>
    /// <param name="inFight">Whether a boss fight is running in the local player's room.</param>
    public MenuOwner(SkinLibrary library, HudOwner hud, ModSettings settings, Localizer texts, VisualTrace trace, Action<SkinChoice> choose,
        Action<SkinChoice> chooseHud, Action<Action> guard, Func<bool> inFight)
    {
        _hud = hud;
        _chooseHud = chooseHud;
        _library = library;
        _settings = settings;
        _texts = texts;
        _trace = trace;
        _choose = choose;
        _guard = guard;
        _inFight = inFight;
        _pause = new PauseEntry(texts);
        _screens = new ScreenHolder(trace);
        _library.CatalogChanged += _ => _guard(CatalogChanged);
        _library.FilesArrived += files => _guard(() => FilesArrived(files));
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
        bool shown = view != null && ui.menuState == MainMenuState.DYNAMIC_MENU && view.Screen.gameObject.activeInHierarchy;
        // The game switches to the screen only when its fade ends; until then the pause menu still reports itself.
        if (_entering && view != null && !shown && ui.menuState == MainMenuState.PAUSE_MENU) return;
        _entering = false;
        if (!shown)
        {
            _trace.ScreenLeft(view == null ? "no screen" : ui.menuState != MainMenuState.DYNAMIC_MENU ? "menu " + ui.menuState : "screen hidden");
            Do(_state.Handle(MenuEvent.Closed));
            return;
        }
        VisualMenuView.Fit(view.Screen);
        if (view.Dialog.IsOpen) return;
        HeroActions actions = LiveObject.Exists(InputHandler.Instance) ? InputHandler.Instance.inputActions : null;
        // On the list and the option above it, left and right switch tabs; the buttons below keep them to move
        // between each other.
        EventSystem events = EventSystem.current;
        GameObject selected = LiveObject.Exists(events) ? events.currentSelectedGameObject : null;
        bool listed = selected != null && (selected == view.RowOf(view.Browsed).gameObject || selected == view.AutoDownloadButton.gameObject);
        if (actions != null && listed)
        {
            if (actions.left.WasPressed) ShowTab(view, MenuTab.Knight);
            else if (actions.right.WasPressed) ShowTab(view, MenuTab.Hud);
        }
        // A family's variant steps with Q and E, or the controller's bumpers.
        if (Input.GetKeyDown(KeyCode.Q) || actions?.paneLeft.WasPressed == true) view.Cycle(-1);
        else if (Input.GetKeyDown(KeyCode.E) || actions?.paneRight.WasPressed == true) view.Cycle(1);
        // The game's menus ignore the mouse wheel, so the list reads it here.
        float wheel = Input.mouseScrollDelta.y;
        if (wheel != 0) view.Wheel(wheel);
        // The menu's own shortcut for the author's source; controllers reach the same button by navigation.
        if (view.BrowsingWithSource && Input.GetKeyDown(KeyCode.F)) ShowSource(view, view.Browsed);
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
        _library.Refresh();
        Fill(view);
        Browse(view, Applied);
        view.Highlight(view.Browsed);
        bool notice = !_settings.CommunityNoticeSeen && _library.State.Catalog.Skins.Count > 0;
        // The menu selects its default highlight when the transition ends, so the notice must be that highlight.
        if (notice) view.Screen.defaultHighlight = view.Dialog.Primary;
        _entering = true;
        ui.UIGoToDynamicMenu(view.Screen);
        if (notice) ShowNotice(view);
    }

    private VisualMenuView Build()
    {
        VisualMenuView view = null;
        // The screen's buttons are game events too; they run inside the boundary like a frame does.
        view = new VisualMenuView(_library.Sheets, _library.HudSheets, _hud, _texts,
            visual => _guard(() => Browse(view, visual)),
            visual => _guard(() => Confirm(view, visual)),
            visual => _guard(() => ShowSource(view, visual)),
            () => _guard(() => ToggleAutoDownload(view)),
            tab => _guard(() => ShowTab(view, tab)),
            () => _guard(Back));
        return view;
    }

    /// <summary>What the current tab has in use: the skin this copy wears, or its HUD.</summary>
    private SkinChoice Applied => _tab == MenuTab.Hud ? _settings.Hud : _settings.Choice;

    /// <summary>
    /// Lists the current tab's part of the catalog; the note about the site shows only once it has answered that it
    /// is out of reach.
    /// </summary>
    private void Fill(VisualMenuView view)
    {
        CatalogState state = _library.State;
        bool hud = _tab == MenuTab.Hud;
        VisualSheets sheets = hud ? _library.HudSheets : _library.Sheets;
        view.SetEntries(_tab, SkinMenu.Entries(hud ? state.Huds : state.Catalog, state.Online, sheets.Has, GameLanguage.Current()), _library.Answered && !state.Online);
        view.Refresh(Applied, _library.IsDownloading);
        view.SetAutoDownload(_settings.AutoDownloadOthers);
    }

    private void Browse(VisualMenuView view, SkinChoice visual)
    {
        view.Browse(visual);
        _library.Browse(view.Sheets, view.Browsed, SkinMenu.Around(view.Entries, view.Browsed), new[] { Applied });
    }

    private void ShowTab(VisualMenuView view, MenuTab tab)
    {
        if (tab == view.Tab) return;
        _tab = tab;
        Fill(view);
        Browse(view, Applied);
        Reselect(view);
    }

    private void CatalogChanged()
    {
        if (!(OpenView is VisualMenuView view)) return;
        bool selected = LiveObject.Exists(EventSystem.current) && EventSystem.current.currentSelectedGameObject == view.RowOf(view.Browsed).gameObject;
        SkinChoice browsed = view.Browsed;
        Fill(view);
        Browse(view, browsed);
        if (selected && !view.Dialog.IsOpen) Reselect(view);
    }

    private void FilesArrived(ICollection<string> files)
    {
        if (!(OpenView is VisualMenuView view)) return;
        view.Refresh(Applied, _library.IsDownloading);
        if (files.Contains(_library.PreviewOf(view.Browsed))) view.ShowPreview();
    }

    /// <summary>A change of skin in the middle of a fight asks first; the others, and every HUD, take effect at once.</summary>
    private void Confirm(VisualMenuView view, SkinChoice visual)
    {
        if (_tab == MenuTab.Hud || visual == _settings.Choice || !_inFight())
        {
            Wear(view, visual);
            return;
        }
        view.Dialog.Show(_texts.Get("visuals.fightChange.title"), _texts.Get("visuals.fightChange.body"), null,
            _texts.Get("visuals.fightChange.confirm"), () => Wear(view, visual),
            _texts.Get("visuals.back"), null, () => Reselect(view));
    }

    private void Wear(VisualMenuView view, SkinChoice visual)
    {
        if (_tab == MenuTab.Hud) _chooseHud(visual);
        else _choose(visual);
        view.Refresh(Applied, _library.IsDownloading);
        view.Flash();
    }

    private void ToggleAutoDownload(VisualMenuView view)
    {
        _settings.AutoDownloadOthers = !_settings.AutoDownloadOthers;
        view.SetAutoDownload(_settings.AutoDownloadOthers);
    }

    private void ShowNotice(VisualMenuView view)
    {
        view.Dialog.Show(_texts.Get("visuals.notice.title"), _texts.Get("visuals.notice.body"), Community.DiscordLabel,
            _texts.Get("visuals.notice.ok"), Seen,
            _texts.Get("visuals.notice.discord"), () => { Seen(); Application.OpenURL(Community.DiscordUrl); },
            () => Reselect(view));
    }

    private void Seen() => _settings.CommunityNoticeSeen = true;

    private void ShowSource(VisualMenuView view, SkinChoice visual)
    {
        string source = view.Source(visual);
        CatalogSkin skin = _library.State.All.Skin(visual.Skin);
        if (source == null || skin == null) return;
        string name = CatalogText.In(skin.Name, GameLanguage.Current());
        string body = _texts.Get(OnDiscord(source) ? "visuals.sourceDialog.discord" : "visuals.sourceDialog.web", name, skin.Author.Name);
        view.Dialog.Show(_texts.Get("visuals.sourceDialog.title"), body, null,
            _texts.Get("visuals.sourceDialog.open"), () => Application.OpenURL(source),
            _texts.Get("visuals.back"), null, () => Reselect(view));
    }

    private static bool OnDiscord(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out Uri source)
        && (source.Host == "discord.com" || source.Host == "discordapp.com" || source.Host.EndsWith(".discord.com", StringComparison.Ordinal));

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
