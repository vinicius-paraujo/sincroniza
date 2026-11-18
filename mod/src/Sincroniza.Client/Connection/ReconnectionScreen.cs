using System;
using Modding;
using Sincroniza.Client.Ui;
using Sincroniza.Core.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sincroniza.Client.Connection
{
    /// <summary>
    /// The screen shown while the server is out of reach: the game darkened behind a band with the state, the
    /// time or attempt, a line on what happens to progress, and a button to leave for the menu.
    /// </summary>
    public sealed class ReconnectionScreen : MonoBehaviour
    {
        private const float FadeSpeed = 4f;

        private Localizer _texts;
        private CanvasGroup _group;
        private Image _veil;
        private Text _title;
        private Text _counter;
        private Text _detail;
        private Text _buttonLabel;
        private GameObject _button;
        private Action _onButton;
        private float _targetAlpha;
        private float _veilAlpha;
        private bool _dots;
        private bool _interactive;
        private bool _startedUiInput;

        public static ReconnectionScreen Create(Localizer texts)
        {
            var canvas = UiFactory.Canvas("Sincroniza Reconnection", sortingOrder: 60);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            var screen = canvas.gameObject.AddComponent<ReconnectionScreen>();
            screen.Build(canvas.transform, texts);
            ModHooks.CursorHook += screen.Cursor;
            return screen;
        }

        public void ShowReconnecting(string counter, Action leave)
        {
            Set(_texts.Get("reconnect.title"), counter, _texts.Get("reconnect.paused"), _texts.Get("reconnect.leave"), leave, 0.45f, dots: true);
        }

        public void ShowRestored()
        {
            Set(_texts.Get("reconnect.restored"), null, _texts.Get("reconnect.resuming"), null, null, 0.15f, dots: false);
        }

        public void ShowFailed(Action dismiss)
        {
            Set(_texts.Get("reconnect.failed"), _texts.Get("reconnect.failed.detail"), _texts.Get("reconnect.failed.text"),
                _texts.Get("reconnect.back"), dismiss, 0.7f, dots: false);
        }

        public void Hide()
        {
            _targetAlpha = 0f;
            _group.blocksRaycasts = false;
            SetInteractive(false);
        }

        private void Set(string title, string counter, string detail, string button, Action onButton, float veil, bool dots)
        {
            _title.text = title;
            _dots = dots;
            _counter.text = counter ?? string.Empty;
            _counter.gameObject.SetActive(counter != null);
            _detail.text = detail;
            _button.SetActive(button != null);
            _buttonLabel.text = button ?? string.Empty;
            _onButton = onButton;
            _veilAlpha = veil;
            _targetAlpha = 1f;
            _group.blocksRaycasts = button != null;
            SetInteractive(button != null);
        }

        // During play the game ignores the mouse and menu confirmation until a menu turns its UI input on, as the
        // pause menu does; the screen does the same while it offers the button, and only undoes what it did.
        private void SetInteractive(bool interactive)
        {
            if (interactive == _interactive) return;
            _interactive = interactive;
            var game = GameManager.instance;
            if (interactive && game != null && game.gameState == GlobalEnums.GameState.PLAYING)
            {
                game.inputHandler.StartUIInput();
                _startedUiInput = true;
            }
            else if (!interactive && _startedUiInput)
            {
                _startedUiInput = false;
                if (game != null && game.gameState == GlobalEnums.GameState.PLAYING && !game.isPaused) game.inputHandler.StopUIInput();
            }
        }

        // The Modding API decides the cursor every frame during play: shown only while the game is paused. Taking
        // that hook keeps the same rule and adds the reconnection screen, whose button needs the mouse.
        private void Cursor()
        {
            UnityEngine.Cursor.visible = _interactive || (GameManager.instance != null && GameManager.instance.isPaused);
        }

        // Menus are navigated through the selected button, which is how the keyboard and the controller press it.
        private void KeepInteractive()
        {
            if (!_interactive) return;
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != _button) events.SetSelectedGameObject(_button);
        }

        private void Build(Transform root, Localizer texts)
        {
            _texts = texts;
            _group = root.GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;

            _veil = UiFactory.Image(root, "Veil", null, new Color(0, 0, 0, 0), Vector2.zero, new Vector2(4000, 4000));
            var panel = UiFactory.Node(root, "Band", new Vector2(0.5f, 0.5f), new Vector2(0, 90), new Vector2(1200, 260));
            var band = UiFactory.Image(panel, "Background", DrawnSprites.Band, Palette.DarkBrown * new Color(1, 1, 1, 0.78f), Vector2.zero, panel.sizeDelta);
            band.type = Image.Type.Simple;

            _title = UiFactory.Text(panel, "Title", GameFonts.Title, 52, Palette.LilacWhite, new Vector2(0, 82), new Vector2(1100, 64));
            _counter = UiFactory.Text(panel, "Counter", GameFonts.Title, 32, Palette.Amber, new Vector2(0, 30), new Vector2(1100, 40));
            _detail = UiFactory.Text(panel, "Detail", GameFonts.Body, 30, Palette.LilacWhite, new Vector2(0, -16), new Vector2(1100, 40));
            _detail.fontStyle = FontStyle.Italic;
            BuildButton(panel);
        }

        private void BuildButton(Transform panel)
        {
            var frame = UiFactory.Image(panel, "Button", null, Color.white, new Vector2(0, -84), new Vector2(330, 54));
            frame.raycastTarget = true;
            UiFactory.Image(frame.transform, "Fill", null, Palette.DarkBrown, Vector2.zero, new Vector2(326, 50));
            _buttonLabel = UiFactory.Text(frame.transform, "Label", GameFonts.Title, 26, Palette.LilacWhite, Vector2.zero, new Vector2(320, 50));
            var button = frame.gameObject.AddComponent<Button>();
            // The button stays selected for the keyboard and the controller, and Unity lets the selected look win
            // over the hover one; the border is lit by the pointer directly instead.
            button.transition = Selectable.Transition.None;
            frame.color = Palette.Brown;
            frame.gameObject.AddComponent<PointerHighlight>().Graphic = frame;
            button.onClick.AddListener(() => _onButton?.Invoke());
            _button = frame.gameObject;
        }

        private void Update()
        {
            KeepInteractive();
            _group.alpha = Mathf.MoveTowards(_group.alpha, _targetAlpha, FadeSpeed * Time.unscaledDeltaTime);
            var veil = _veil.color.a;
            _veil.color = new Color(0, 0, 0, Mathf.MoveTowards(veil, _veilAlpha, FadeSpeed * Time.unscaledDeltaTime));
            if (_dots)
            {
                var count = 1 + (int)(Time.unscaledTime * 2f) % 3;
                _title.text = _texts.Get("reconnect.title") + new string('.', count);
            }
        }
    }

    /// <summary>Lights a graphic in amber while the pointer is over it, and brightens it while pressed.</summary>
    public sealed class PointerHighlight : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public Graphic Graphic;
        private bool _inside;

        public void OnPointerEnter(PointerEventData data) => Paint(_inside = true, false);
        public void OnPointerExit(PointerEventData data) => Paint(_inside = false, false);
        public void OnPointerDown(PointerEventData data) => Paint(_inside, true);
        public void OnPointerUp(PointerEventData data) => Paint(_inside, false);

        private void OnDisable() => Paint(_inside = false, false);

        private void Paint(bool inside, bool pressed)
        {
            if (Graphic != null) Graphic.color = pressed ? Palette.LilacWhite : inside ? Palette.Amber : Palette.Brown;
        }
    }
}
