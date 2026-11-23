using System;
using System.Linq;
using GlobalEnums;
using Sincroniza.Core.Localization;
using Sincroniza.Client.Localization;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Visuals;
using UnityEngine.EventSystems;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Visuals;

public sealed class VisualMenu : MonoBehaviour
{
    private VisualClient _client;
    private Localizer _texts;
    private ILog _log;
    private VisualMenuView _view;
    private MenuScreen _installedPause, _failedPause;
    private Text _pauseLabel, _pauseTitle;

    public static void Attach(VisualClient client, Localizer texts, ILog log)
    {
        VisualMenu menu = client.gameObject.AddComponent<VisualMenu>();
        menu._client = client; menu._texts = texts; menu._log = log;
    }

    private void Update()
    {
        MenuScreen pause = UIManager.instance?.pauseMenuScreen;
        if (pause?.controls == null) return;
        if (pause == _installedPause)
        {
            VisualMenuView.Fit(pause);
            if (_view != null) VisualMenuView.Fit(_view.Screen);
            _pauseLabel.text = _texts.Get("visuals.title");
            _pauseTitle.text = _texts.Get("visuals.pauseTitle");
        }
        else if (pause != _failedPause && UIManager.instance.menuState == MainMenuState.PAUSE_MENU)
        {
            try { Install(pause); }
            catch (Exception error)
            {
                // A cosmetic menu must never prevent the native pause menu from working.
                _failedPause = pause;
                _log.Warn($"Could not add the visuals menu: {error}");
            }
        }
    }

    private void Install(MenuScreen pause)
    {
        // PauseMenuButton and the API's MenuButton are siblings; preserve the native pause actions.
        PauseMenuButton[] native = pause.controls.GetComponentsInChildren<PauseMenuButton>(true).OrderBy(b => (int)b.pauseButtonType).ToArray();
        if (native.Length != 3) return;
        VisualMenuView.Fit(pause);
        var controls = (RectTransform)pause.controls.transform;
        foreach (LayoutGroup layout in controls.GetComponents<LayoutGroup>()) layout.enabled = false;
        ContentSizeFitter fitter = controls.GetComponent<ContentSizeFitter>();
        if (fitter != null) fitter.enabled = false;
        VisualMenuView.Place(controls, VisualMenuLayout.Screen);
        MenuButton entry = VisualMenuView.Button(controls, "SincronizaVisuals", VisualMenuLayout.PauseRow(1), Open,
            () => UIManager.instance.TogglePauseGame(), 40);
        _pauseLabel = entry.GetComponentInChildren<Text>();
        _pauseLabel.GetComponent<ContentSizeFitter>().enabled = true;
        CopyCursor(native[0].leftCursor, entry.leftCursor);
        CopyCursor(native[0].rightCursor, entry.rightCursor);
        entry.proceed = true;

        var buttons = new MenuSelectable[] { native[0], entry, native[1], native[2] };
        for (int i = 0; i < buttons.Length; i++)
        {
            MenuSelectable button = buttons[i];
            VisualMenuView.Place((RectTransform)button.transform, VisualMenuLayout.PauseRow(i));
            button.GetComponentInChildren<Text>().fontSize = 40;
            button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length],
                selectOnDown = buttons[(i + 1) % buttons.Length],
            };
        }
        // The extra row needs its own space; the old fleurs were positioned for only three options.
        if (pause.topFleur != null) pause.topFleur.gameObject.SetActive(false);
        if (pause.bottomFleur != null) pause.bottomFleur.gameObject.SetActive(false);
        pause.topFleur = pause.bottomFleur = null;
        pause.title = VisualMenuView.Group(pause.transform, "SincronizaPauseHeader");
        _pauseTitle = VisualMenuView.Text(pause.title.transform, "Title", 61, VisualMenuLayout.PauseTitle);
        _pauseTitle.text = _texts.Get("visuals.pauseTitle");
        _pauseLabel.text = _texts.Get("visuals.title");
        pause.defaultHighlight = native[0];
        _installedPause = pause;
        _log.Info("Visuals button added to the pause menu.");
    }

    private static void CopyCursor(Animator source, Animator target)
    {
        // The live pause cursor includes the native sprite and animation state, unlike an empty API image.
        target.runtimeAnimatorController = source.runtimeAnimatorController;
        target.enabled = true;
        Image original = source.GetComponent<Image>();
        Image image = target.GetComponent<Image>();
        image.sprite = original.sprite;
        image.material = original.material;
        image.color = original.color;
        image.enabled = true;
        // The source may be selected. Apply the native hidden state after copying its visible sprite.
        target.Rebind();
        target.Update(0f);
    }

    private void Open()
    {
        if (_view == null) _view = new VisualMenuView(_client.Sheets, _texts, Browse, Confirm, ShowSource, Back);
        _view.Refresh(_client.Selected);
        _view.Browse(_client.Selected);
        _view.Highlight(_client.Selected);
        bool notice = !_client.Settings.CommunityNoticeSeen && _client.Sheets.Available.Any(_client.Sheets.IsCommunity);
        // The menu selects its default highlight when the transition ends, so the notice must be that highlight.
        if (notice) _view.Screen.defaultHighlight = _view.Dialog.Primary;
        UIManager.instance.UIGoToDynamicMenu(_view.Screen);
        if (notice) ShowNotice();
    }

    private void Browse(byte visual) => _view.Browse(visual);
    private void Confirm(byte visual)
    {
        _client.Choose(visual);
        _view.Refresh(_client.Selected);
        _view.Flash();
    }

    private void ShowNotice()
    {
        _view.Dialog.Show(_texts.Get("visuals.notice.title"), _texts.Get("visuals.notice.body"), Community.DiscordLabel,
            _texts.Get("visuals.notice.ok"), Seen,
            _texts.Get("visuals.notice.discord"), () => { Seen(); Application.OpenURL(Community.DiscordUrl); },
            Reselect);
    }

    private void Seen() => _client.Settings.CommunityNoticeSeen = true;

    private void ShowSource(byte visual)
    {
        SkinManifest manifest = _client.Sheets.Manifest(visual);
        if (manifest == null) return;
        string name = manifest.NameIn(GameLanguage.Current());
        string body = _texts.Get(manifest.PublishedOnDiscord ? "visuals.sourceDialog.discord" : "visuals.sourceDialog.web", name, manifest.Author);
        _view.Dialog.Show(_texts.Get("visuals.sourceDialog.title"), body, null,
            _texts.Get("visuals.sourceDialog.open"), () => Application.OpenURL(manifest.Source),
            _texts.Get("visuals.back"), null, Reselect);
    }

    private void Reselect()
    {
        _view.Highlight(_view.Browsed);
        EventSystem.current?.SetSelectedGameObject(_view.RowOf(_view.Browsed).gameObject);
    }

    private void LateUpdate()
    {
        if (_view == null || _view.Dialog.IsOpen || UIManager.instance?.menuState != MainMenuState.DYNAMIC_MENU || !_view.Screen.gameObject.activeInHierarchy) return;
        // Left and right on a family row pick the variant, from the keyboard or a controller.
        HeroActions actions = InputHandler.Instance?.inputActions;
        if (actions != null && EventSystem.current?.currentSelectedGameObject == _view.RowOf(_view.Browsed).gameObject)
        {
            if (actions.left.WasPressed) _view.Cycle(-1);
            else if (actions.right.WasPressed) _view.Cycle(1);
        }
        // The menu's own shortcut for the author's source; controllers reach the same button by navigation.
        if (_view.BrowsingCommunity && Input.GetKeyDown(KeyCode.F)) ShowSource(_view.Browsed);
    }

    private static void Back() => UIManager.instance.UILeaveDynamicMenu(UIManager.instance.pauseMenuScreen, MainMenuState.PAUSE_MENU);
}

public sealed class VisualFlash : MonoBehaviour
{
    private Image _image;
    private void Awake() => _image = GetComponent<Image>();
    private void Update()
    {
        Color color = _image.color;
        color.a = Mathf.MoveTowards(color.a, 0f, Time.unscaledDeltaTime * 3f);
        _image.color = color;
    }
}
