using System.Collections;
using System.Collections.Generic;
using Sincroniza.Client.Ui;
using Sincroniza.Core.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Barrier
{
    /// <summary>
    /// The on-screen wait: a band at the bottom centre with the title, one mask per player and how to leave,
    /// plus a soft glow around the waiting knight. When everyone is there, a large number counts down
    /// in the middle of the screen.
    /// </summary>
    public sealed class WaitingIndicator : MonoBehaviour, IWaitingIndicator
    {
        private const float FadeSpeed = 4f;
        private const float StartingPause = 1.1f;
        private const float FlashSeconds = 0.5f;
        private const float MaskSpacing = 48f;

        private readonly List<Image> _masks = new List<Image>();
        private Localizer _texts;
        private CanvasGroup _group;
        private RectTransform _maskRow;
        private Text _title;
        private Text _leaveBefore;
        private Text _leaveAfter;
        private Image _buttonImage;
        private Text _buttonSymbol;
        private GameObject _hint;
        private Image _glow;
        private Image _flash;
        private Text _number;
        private float _targetAlpha;
        private float _countdownEnd = -1f;

        public static WaitingIndicator Create(Localizer texts)
        {
            var canvas = UiFactory.Canvas("Sincroniza Waiting Indicator", sortingOrder: 50);
            var indicator = canvas.gameObject.AddComponent<WaitingIndicator>();
            indicator.Build(canvas.transform, texts);
            return indicator;
        }

        public void Show(int waiting, int required)
        {
            StopCountdown();
            _title.text = _texts.Get("barrier.waiting");
            _hint.SetActive(true);
            RefreshButton();
            SetMasks(waiting, required);
            _targetAlpha = 1f;
        }

        public void Countdown(float seconds)
        {
            _targetAlpha = 1f;
            _title.text = _texts.Get("barrier.starting");
            _hint.SetActive(false);
            SetMasks(_masks.Count, _masks.Count);
            _countdownEnd = Time.unscaledTime + seconds;
        }

        public void FightStarting()
        {
            // After a countdown the announcement was already on screen for its whole length.
            var counted = _countdownEnd >= 0f;
            StopCountdown();
            _targetAlpha = 1f;
            _group.alpha = 1f;
            _title.text = _texts.Get("barrier.starting");
            _hint.SetActive(false);
            SetMasks(_masks.Count, _masks.Count);
            StartCoroutine(StartFight(counted ? 0f : StartingPause));
        }

        public void Hide()
        {
            StopCountdown();
            _targetAlpha = 0f;
        }

        private void StopCountdown()
        {
            _countdownEnd = -1f;
            _number.enabled = false;
        }

        private void Build(Transform root, Localizer texts)
        {
            _texts = texts;
            _group = root.GetComponent<CanvasGroup>();
            _group.alpha = 0f;

            var bottom = new Vector2(0.5f, 0f);
            var panel = UiFactory.Node(root, "Band", bottom, new Vector2(0, 150), new Vector2(960, 170));
            var band = UiFactory.Image(panel, "Background", DrawnSprites.Band, Palette.DarkBrown * new Color(1, 1, 1, 0.66f), Vector2.zero, panel.sizeDelta);
            band.type = Image.Type.Simple;

            _title = UiFactory.Text(panel, "Title", GameFonts.Title, 44, Palette.LilacWhite, new Vector2(0, 42), new Vector2(900, 56));
            _maskRow = UiFactory.Node(panel, "Masks", new Vector2(0.5f, 0.5f), new Vector2(0, -8), new Vector2(400, 44));
            BuildHint(panel);

            _glow = UiFactory.Image(root, "Glow", DrawnSprites.Glow, Palette.Amber * new Color(1, 1, 1, 0.45f), Vector2.zero, new Vector2(190, 280));
            _flash = UiFactory.Image(root, "Flash", null, new Color(1, 1, 1, 0), Vector2.zero, new Vector2(4000, 4000));
            _number = UiFactory.Text(root, "Countdown", GameFonts.Title, 220, Palette.LilacWhite, new Vector2(0, 110), new Vector2(400, 280));
            _number.verticalOverflow = VerticalWrapMode.Overflow;
            _number.enabled = false;
        }

        private void BuildHint(Transform panel)
        {
            _hint = UiFactory.Node(panel, "Leave", new Vector2(0.5f, 0.5f), new Vector2(0, -52), new Vector2(800, 44)).gameObject;
            var layout = _hint.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 10;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            _leaveBefore = UiFactory.Text(_hint.transform, "Before", GameFonts.Body, 28, Palette.LilacWhite, Vector2.zero, Vector2.zero);
            _leaveBefore.fontStyle = FontStyle.Italic;

            var button = UiFactory.Node(_hint.transform, "Button", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
            button.gameObject.AddComponent<LayoutElement>().preferredWidth = 40;
            _buttonImage = UiFactory.Image(button, "Sprite", null, Color.white, Vector2.zero, new Vector2(40, 40));
            _buttonSymbol = UiFactory.Text(button, "Symbol", GameFonts.Title, 22, Palette.LilacWhite, Vector2.zero, new Vector2(40, 40));

            _leaveAfter = UiFactory.Text(_hint.transform, "After", GameFonts.Body, 28, Palette.LilacWhite, Vector2.zero, Vector2.zero);
            _leaveAfter.fontStyle = FontStyle.Italic;
        }

        // The button follows the player's own binding and switches between keyboard and controller.
        private void RefreshButton()
        {
            _leaveBefore.text = _texts.Get("barrier.leave.before");
            _leaveAfter.text = _texts.Get("barrier.leave.after");

            var skins = UIManager.instance != null ? UIManager.instance.uiButtonSkins : null;
            var skin = skins != null ? skins.GetButtonSkinFor(GlobalEnums.HeroActionButton.DASH) : null;
            _buttonImage.sprite = skin?.sprite;
            _buttonImage.enabled = skin?.sprite != null;
            _buttonSymbol.text = skin?.symbol ?? string.Empty;
        }

        private void SetMasks(int filled, int total)
        {
            while (_masks.Count < total)
            {
                _masks.Add(UiFactory.Image(_maskRow, "Mask", DrawnSprites.MaskOutline, Palette.Amber, Vector2.zero, new Vector2(32, 42)));
            }

            for (var i = 0; i < _masks.Count; i++)
            {
                var mask = _masks[i];
                mask.gameObject.SetActive(i < total);
                mask.rectTransform.anchoredPosition = new Vector2((i - (total - 1) / 2f) * MaskSpacing, 0);
                var arrived = i < filled;
                mask.sprite = arrived ? DrawnSprites.MaskFilled : DrawnSprites.MaskOutline;
                mask.color = arrived ? Palette.LilacWhite : Palette.Amber * new Color(1, 1, 1, 0.7f);
            }
        }

        private IEnumerator StartFight(float pause)
        {
            if (pause > 0f) yield return new WaitForSecondsRealtime(pause);

            for (var t = 0f; t < FlashSeconds; t += Time.unscaledDeltaTime)
            {
                _flash.color = new Color(1, 1, 1, 0.7f * Mathf.Sin(Mathf.PI * t / FlashSeconds));
                if (t > FlashSeconds / 2f)
                {
                    _group.alpha = 0f;
                    _targetAlpha = 0f;
                }

                yield return null;
            }

            // A frame of half a second or more, common while a fight starts, can end the flash before its middle;
            // the band must still go, or it stays on screen for the whole fight.
            _group.alpha = 0f;
            _targetAlpha = 0f;
            _flash.color = new Color(1, 1, 1, 0);
        }

        private void Update()
        {
            _group.alpha = Mathf.MoveTowards(_group.alpha, _targetAlpha, FadeSpeed * Time.unscaledDeltaTime);
            FollowKnight();
            ShowNumber();
        }

        // Each second starts large and settles, like a stamp; the last one stays until the server releases.
        private void ShowNumber()
        {
            if (_countdownEnd < 0f) return;
            var left = Mathf.Max(0f, _countdownEnd - Time.unscaledTime);
            var second = Mathf.Max(1, Mathf.CeilToInt(left));
            var into = Mathf.Clamp01(second - left);
            _number.enabled = true;
            _number.text = second.ToString();
            _number.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, Mathf.Clamp01(into / 0.2f));
            _number.color = Palette.LilacWhite * new Color(1, 1, 1, left > 0f ? Mathf.Clamp01(into / 0.15f) : 1f);
        }

        // The glow pulses slowly around the knight, which is held in place while waiting.
        private void FollowKnight()
        {
            var hero = HeroController.instance;
            var camera = GameCameras.instance != null ? GameCameras.instance.mainCamera : null;
            _glow.enabled = hero != null && camera != null && _targetAlpha > 0f;
            if (!_glow.enabled)
            {
                return;
            }

            var screen = camera.WorldToScreenPoint(hero.transform.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, null, out var local);
            _glow.rectTransform.anchoredPosition = local;
            _glow.color = Palette.Amber * new Color(1, 1, 1, 0.5f + 0.15f * Mathf.Sin(Time.unscaledTime * 2.6f));
        }
    }
}
