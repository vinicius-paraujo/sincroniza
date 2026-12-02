using System.Collections.Generic;
using System.Linq;
using GlobalEnums;
using Sincroniza.Client.Ui;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sincroniza.Client.Feedback;

/// <summary>
/// The way from the game to the Sincroniza community: a welcome the first time the game opens with the mod, and a bug
/// button on the main menu and on the pause menu. Both lead to the community's Discord after a message that says the
/// link opens in the browser.
/// </summary>
public sealed class FeedbackOverlay : MonoBehaviour
{
    // The main menu fades in after the title screen; the welcome waits for it to settle.
    private const float WelcomeDelay = 1.2f;
    private static readonly MenuBox BugBox = new MenuBox(1792, 40, 88, 88);

    private readonly Dictionary<Selectable, Selectable> _replacedRight = new Dictionary<Selectable, Selectable>();
    private Localizer _texts;
    private ModSettings _settings;
    private CanvasGroup _group;
    private VisualDialog _dialog;
    private MenuButton _bug;
    private Image _icon;
    private CanvasGroup _linked;
    private MainMenuState _dialogState;
    private Selectable _returnTo;
    private float _mainMenuSince = -1;

    /// <summary>The overlay of this game, for the development scenarios.</summary>
    public static FeedbackOverlay Instance { get; private set; }

    /// <summary>Keeps the welcome from appearing on its own, so scenarios that never answer it run unobstructed.</summary>
    public static bool WelcomeSuppressed { get; set; }

    public bool DialogOpen => _dialog.IsOpen;

    internal static void Attach(Localizer texts, ModSettings settings)
    {
        Canvas canvas = UiFactory.Canvas("Sincroniza Feedback", 900);
        canvas.gameObject.AddComponent<GraphicRaycaster>();
        FeedbackOverlay overlay = canvas.gameObject.AddComponent<FeedbackOverlay>();
        overlay._texts = texts;
        overlay._settings = settings;
        overlay._group = canvas.GetComponent<CanvasGroup>();
        overlay.Build(canvas.transform);
        Instance = overlay;
    }

    /// <summary>Shows the welcome now, whether or not it was seen.</summary>
    public void ShowWelcome()
    {
        UnlinkMenu();
        _dialogState = State();
        _dialog.Show(_texts.Get("feedback.welcome.title"), _texts.Get("feedback.welcome.body"), Community.DiscordLabel,
            _texts.Get("feedback.welcome.discord"), () => { Welcomed(); Application.OpenURL(Community.DiscordUrl); },
            _texts.Get("feedback.welcome.ok"), Welcomed, ReturnToMenu);
    }

    /// <summary>The answer to the bug button: what the link is for, before it opens the browser.</summary>
    public void ShowReport()
    {
        UnlinkMenu();
        _dialogState = State();
        _dialog.Show(_texts.Get("feedback.report.title"), _texts.Get("feedback.report.body"), Community.DiscordLabel,
            _texts.Get("feedback.report.open"), () => Application.OpenURL(Community.DiscordUrl),
            _texts.Get("visuals.back"), null, ReturnToMenu);
    }

    /// <summary>Closes the open message as cancelling does.</summary>
    public void CloseDialog() => _dialog.Dismiss();

    /// <summary>Selects the bug button, as moving right from the menu does.</summary>
    public void SelectBug()
    {
        if (_bug.gameObject.activeInHierarchy) EventSystem.current?.SetSelectedGameObject(_bug.gameObject);
    }

    private void Build(Transform canvas)
    {
        RectTransform root = VisualMenuView.Group(canvas, "Feedback").GetComponent<RectTransform>();
        _bug = VisualMenuView.Button(root, "SincronizaBug", BugBox, () => ShowReport(), ReturnToMenu, 20);
        _bug.GetComponentInChildren<Text>().text = string.Empty;
        _icon = UiFactory.Image(_bug.transform, "Icon", DrawnSprites.Bug, Palette.LilacWhite, Vector2.zero, new Vector2(64, 64));
        _bug.gameObject.AddComponent<BugFocus>().Icon = _icon;
        _bug.gameObject.SetActive(false);
        _dialog = new VisualDialog(root);
        // The veil takes the clicks meant for the menu behind the message.
        root.Find("Dialog/Veil").GetComponent<Image>().raycastTarget = true;
    }

    private void LateUpdate()
    {
        UIManager ui = UIManager.instance;
        MainMenuState state = State();
        CanvasGroup screen = Screen(ui, state);
        if (_dialog.IsOpen && state != _dialogState) _dialog.Dismiss();

        float shown = Visibility(screen);
        bool bug = shown > 0 && !_dialog.IsOpen;
        if (_bug.gameObject.activeSelf != bug) _bug.gameObject.SetActive(bug);
        _group.alpha = _dialog.IsOpen ? 1 : shown;
        if (bug) LinkMenu(screen);
        else if (!_dialog.IsOpen) UnlinkMenu();
        RememberMenuSelection();

        _mainMenuSince = state == MainMenuState.MAIN_MENU ? (_mainMenuSince < 0 ? Time.unscaledTime : _mainMenuSince) : -1;
        if (!_settings.WelcomeSeen && !WelcomeSuppressed && !_dialog.IsOpen && _mainMenuSince >= 0 && shown >= 1
            && Time.unscaledTime - _mainMenuSince >= WelcomeDelay)
        {
            ShowWelcome();
        }
    }

    private static MainMenuState State()
    {
        UIManager ui = UIManager.instance;
        return LiveObject.Exists(ui) ? ui.menuState : MainMenuState.LOGO;
    }

    // The main menu is a plain group of options; the pause menu is a menu screen with its own group.
    private static CanvasGroup Screen(UIManager ui, MainMenuState state)
    {
        if (!LiveObject.Exists(ui)) return null;
        if (state == MainMenuState.MAIN_MENU) return ui.mainMenuScreen;
        if (state == MainMenuState.PAUSE_MENU && LiveObject.Exists(ui.pauseMenuScreen)) return ui.pauseMenuScreen.GetComponent<CanvasGroup>();
        return null;
    }

    // The button follows the menu's own fade, so it never shows over a screen that is still coming in or leaving.
    private static float Visibility(CanvasGroup screen)
    {
        if (!LiveObject.Exists(screen) || !screen.gameObject.activeInHierarchy) return 0;
        return screen.alpha;
    }

    private void Welcomed() => _settings.WelcomeSeen = true;

    // Moving right from any option of the menu reaches the bug button; the menu's other directions stay as they were.
    private void LinkMenu(CanvasGroup screen)
    {
        if (screen != _linked) UnlinkMenu();
        _linked = screen;
        foreach (MenuSelectable option in screen.GetComponentsInChildren<MenuSelectable>())
        {
            if (!option.interactable) continue;
            Navigation navigation = option.navigation;
            if (navigation.mode == Navigation.Mode.Explicit && navigation.selectOnRight == _bug) continue;
            if (navigation.mode != Navigation.Mode.Explicit)
            {
                navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = option.FindSelectableOnUp(),
                    selectOnDown = option.FindSelectableOnDown(),
                    selectOnLeft = option.FindSelectableOnLeft(),
                    selectOnRight = option.FindSelectableOnRight(),
                };
            }
            if (!_replacedRight.ContainsKey(option)) _replacedRight[option] = navigation.selectOnRight;
            navigation.selectOnRight = _bug;
            option.navigation = navigation;
        }
    }

    private void UnlinkMenu()
    {
        foreach (KeyValuePair<Selectable, Selectable> pair in _replacedRight)
        {
            if (!LiveObject.Exists(pair.Key)) continue;
            Navigation navigation = pair.Key.navigation;
            if (navigation.selectOnRight != _bug) continue;
            navigation.selectOnRight = pair.Value;
            pair.Key.navigation = navigation;
        }
        _replacedRight.Clear();
        _linked = null;
    }

    private void RememberMenuSelection()
    {
        GameObject selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        if (selected == null || !LiveObject.Exists(_linked) || !selected.transform.IsChildOf(_linked.transform)) return;
        _returnTo = selected.GetComponent<Selectable>();
        Navigation navigation = _bug.navigation;
        navigation.mode = Navigation.Mode.Explicit;
        navigation.selectOnLeft = navigation.selectOnDown = navigation.selectOnUp = _returnTo;
        _bug.navigation = navigation;
    }

    // After a message or a cancel on the button, the selection goes back to where the player left the menu.
    private void ReturnToMenu()
    {
        EventSystem events = EventSystem.current;
        if (!LiveObject.Exists(events)) return;
        Selectable target = LiveObject.Exists(_returnTo) && _returnTo.gameObject.activeInHierarchy ? _returnTo : null;
        if (target == null)
        {
            CanvasGroup screen = Screen(UIManager.instance, State());
            target = LiveObject.Exists(screen) ? screen.GetComponentsInChildren<MenuSelectable>().FirstOrDefault(option => option.interactable) : null;
        }
        if (LiveObject.Exists(target)) events.SetSelectedGameObject(target.gameObject);
    }
}

/// <summary>Colours the bug amber while its button is selected, as the menu's text options do.</summary>
internal sealed class BugFocus : MonoBehaviour, ISelectHandler, IDeselectHandler
{
    public Image Icon;
    public void OnSelect(BaseEventData data) => Icon.color = Palette.Amber;
    public void OnDeselect(BaseEventData data) => Icon.color = Palette.LilacWhite;
    private void OnDisable() => Icon.color = Palette.LilacWhite;
}
