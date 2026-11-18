using Sincroniza.Client.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Spectating.Presentation
{
    // The fixed band at the bottom centre: "Spectating", the watched player's name and the switch arrows.
    public sealed class SpectatorIndicator : MonoBehaviour
    {
        private const float Bottom = 80f;
        private const float ArrowSize = 46f;
        private const float ArrowGap = 42f;
        private const float MinBlockWidth = 307f;
        private const float PulseSeconds = 0.3f;

        private CanvasGroup _group;
        private RectTransform _band;
        private SpacedText _name;
        private RectTransform _left;
        private RectTransform _right;
        private RectTransform _pulsing;
        private float _pulse;
        private float _targetAlpha;

        public static SpectatorIndicator Create(string label)
        {
            var canvas = UiFactory.Canvas("Sincroniza Spectator Indicator", sortingOrder: 52);
            var indicator = canvas.gameObject.AddComponent<SpectatorIndicator>();
            indicator.Build(canvas.transform, label);
            return indicator;
        }

        public void Show(string name)
        {
            SetName(name);
            _targetAlpha = 1f;
        }

        public void Switch(string name, int direction)
        {
            SetName(name);
            _pulsing = direction < 0 ? _left : _right;
            _pulse = PulseSeconds;
        }

        public void Hide() => _targetAlpha = 0f;

        public bool Hidden => _group.alpha <= 0f;

        private void Build(Transform root, string label)
        {
            _group = root.GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;

            _band = UiFactory.Node(root, "Band", new Vector2(0.5f, 0f), new Vector2(0, Bottom + 50f), new Vector2(900, 100));
            var background = UiFactory.Image(_band, "Background", DrawnSprites.Band, Palette.DarkBrown * new Color(1, 1, 1, 0.62f),
                Vector2.zero, _band.sizeDelta);
            background.type = Image.Type.Simple;

            var caption = UiFactory.Text(_band, "Label", GameFonts.Body, 24, Palette.Amber, new Vector2(0, 26), new Vector2(600, 30));
            caption.fontStyle = FontStyle.Italic;
            caption.text = label;
            _name = new SpacedText(_band, "Name", GameFonts.Title, 40, Palette.LilacWhite, new Vector2(0, -12), 5f);

            _left = Arrow(_band, "Left", -1);
            _right = Arrow(_band, "Right", 1);
        }

        private static RectTransform Arrow(Transform parent, string name, int direction)
        {
            var arrow = UiFactory.Image(parent, name, DrawnSprites.Arrow, Palette.Amber, new Vector2(0, -12), new Vector2(ArrowSize, ArrowSize));
            arrow.rectTransform.localScale = new Vector3(direction, 1, 1);
            return arrow.rectTransform;
        }

        private void SetName(string name)
        {
            _name.Set(name.ToUpperInvariant());
            var block = Mathf.Max(MinBlockWidth, _name.Rect.sizeDelta.x);
            var offset = block / 2f + ArrowGap + ArrowSize / 2f;
            _left.anchoredPosition = new Vector2(-offset, _left.anchoredPosition.y);
            _right.anchoredPosition = new Vector2(offset, _right.anchoredPosition.y);
            _band.sizeDelta = new Vector2(2 * offset + ArrowSize + 230f, _band.sizeDelta.y);
            _band.GetChild(0).GetComponent<RectTransform>().sizeDelta = _band.sizeDelta;
        }

        private void Update()
        {
            _group.alpha = Mathf.MoveTowards(_group.alpha, _targetAlpha, 2.5f * Time.unscaledDeltaTime);
            if (_pulsing == null) return;

            _pulse -= Time.unscaledDeltaTime;
            var scale = 1f + 0.25f * Mathf.Clamp01(_pulse / PulseSeconds);
            _pulsing.localScale = new Vector3(Mathf.Sign(_pulsing.localScale.x) * scale, scale, 1);
            if (_pulse <= 0f) _pulsing = null;
        }
    }
}
