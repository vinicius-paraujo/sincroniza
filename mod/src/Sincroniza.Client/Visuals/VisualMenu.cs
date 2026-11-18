using System;
using System.Linq;
using GlobalEnums;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Logging;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Visuals
{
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
            var menu = client.gameObject.AddComponent<VisualMenu>();
            menu._client = client; menu._texts = texts; menu._log = log;
        }

        private void Update()
        {
            var pause = UIManager.instance?.pauseMenuScreen;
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
            var native = pause.controls.GetComponentsInChildren<PauseMenuButton>(true).OrderBy(b => (int)b.pauseButtonType).ToArray();
            if (native.Length != 3) return;
            VisualMenuView.Fit(pause);
            var controls = (RectTransform)pause.controls.transform;
            foreach (var layout in controls.GetComponents<LayoutGroup>()) layout.enabled = false;
            var fitter = controls.GetComponent<ContentSizeFitter>();
            if (fitter != null) fitter.enabled = false;
            VisualMenuView.Place(controls, VisualMenuLayout.Screen);
            var entry = VisualMenuView.Button(controls, "SincronizaVisuals", VisualMenuLayout.PauseRow(1), Open,
                () => UIManager.instance.TogglePauseGame(), 40);
            _pauseLabel = entry.GetComponentInChildren<Text>();
            _pauseLabel.GetComponent<ContentSizeFitter>().enabled = true;
            CopyCursor(native[0].leftCursor, entry.leftCursor);
            CopyCursor(native[0].rightCursor, entry.rightCursor);
            entry.proceed = true;

            var buttons = new MenuSelectable[] { native[0], entry, native[1], native[2] };
            for (var i = 0; i < buttons.Length; i++)
            {
                var button = buttons[i];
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
            var original = source.GetComponent<Image>();
            var image = target.GetComponent<Image>();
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
            if (_view == null) _view = new VisualMenuView(_client.Sheets, _texts, Browse, Confirm, Back);
            _view.Refresh(_client.Selected);
            _view.Browse(_client.Selected);
            _view.Highlight(_client.Selected);
            UIManager.instance.UIGoToDynamicMenu(_view.Screen);
        }
        private void Browse(byte visual) => _view.Browse(visual);
        private void Confirm(byte visual)
        {
            _client.Choose(visual);
            _view.Refresh(_client.Selected);
            _view.Flash();
        }
        private static void Back() => UIManager.instance.UILeaveDynamicMenu(UIManager.instance.pauseMenuScreen, MainMenuState.PAUSE_MENU);
    }

    public sealed class VisualFlash : MonoBehaviour
    {
        private Image _image;
        private void Awake() => _image = GetComponent<Image>();
        private void Update()
        {
            var color = _image.color;
            color.a = Mathf.MoveTowards(color.a, 0f, Time.unscaledDeltaTime * 3f);
            _image.color = color;
        }
    }
}
