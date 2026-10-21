using Sincroniza.Client.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Loading {
    /// <summary>
    /// The Sincroniza loading screen: the mascot over the name, an ornament and an amber bar on black.
    /// It covers the Modding API's bar while the API preloads scenes.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour {
        // Above the API's canvas and the game's own interface while it is visible.
        private const int SortingOrder = 32000;
        private const float BarWidth = 576f;
        private const float FloatHeight = 10f;
        private const float FloatSpeed = 2f;
        private const float LetterSpacing = 18f;
        private const float ShimmerWidth = 160f;
        private const float ShimmerSeconds = 1.6f;

        private CanvasGroup _group;
        private RectTransform _mascot;
        private RectTransform _fill;
        private RectTransform _tip;
        private Text _percent;
        private RectTransform _shimmer;

        public static LoadingScreen Create(string name, Sprite mascot) {
            var canvas = UiFactory.Canvas("Sincroniza Loading Screen", SortingOrder);
            var screen = canvas.gameObject.AddComponent<LoadingScreen>();
            screen.Build(canvas.transform, name, mascot);
            return screen;
        }

        public float Alpha {
            get => _group.alpha;
            set => _group.alpha = value;
        }

        /// <param name="progress">From 0 to 1.</param>
        public void Show(float progress) {
            _fill.sizeDelta = new Vector2(progress * BarWidth, _fill.sizeDelta.y);
            _tip.anchoredPosition = new Vector2(progress * BarWidth - BarWidth / 2f, _tip.anchoredPosition.y);
            _percent.text = Mathf.FloorToInt(progress * 100f) + "%";

            // Before the API reports any progress, a glint runs along the bar instead of showing 0%.
            var waiting = progress <= 0f;
            _shimmer.gameObject.SetActive(waiting);
            _tip.gameObject.SetActive(!waiting);
            _percent.enabled = !waiting;
        }

        private void Build(Transform root, string name, Sprite mascot) {
            _group = root.GetComponent<CanvasGroup>();
            _group.blocksRaycasts = false;

            var black = UiFactory.Image(root, "Background", null, Color.black, Vector2.zero, new Vector2(4000, 4000));
            black.raycastTarget = false;
            UiFactory.Image(root, "Glow", DrawnSprites.Glow, Palette.Amber * new Color(1, 1, 1, 0.10f), new Vector2(0, 20), new Vector2(1100, 800));

            if (mascot != null) {
                var height = 270f;
                var width = height * mascot.rect.width / mascot.rect.height;
                _mascot = UiFactory.Image(root, "Mascot", mascot, Color.white, new Vector2(0, 190), new Vector2(width, height)).rectTransform;
            }

            BuildName(root, name);
            BuildOrnament(root);
            BuildBar(root);
            Show(0f);
        }

        // Unity's text has no letter spacing, so each letter is its own text in a row.
        private static void BuildName(Transform root, string name) {
            var row = UiFactory.Node(root, "Name", new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1200, 70));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = LetterSpacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            foreach (var letter in name.ToUpperInvariant()) {
                var text = UiFactory.Text(row, letter.ToString(), GameFonts.Title, 58, Palette.LilacWhite, Vector2.zero, Vector2.zero);
                text.text = letter.ToString();
            }
        }

        private static void BuildOrnament(Transform root) {
            var color = Palette.Amber;
            UiFactory.Image(root, "Line Left", DrawnSprites.FadeIn, color, new Vector2(-104, -52), new Vector2(172, 2));
            var right = UiFactory.Image(root, "Line Right", DrawnSprites.FadeIn, color, new Vector2(104, -52), new Vector2(172, 2));
            right.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
            var diamond = UiFactory.Image(root, "Diamond", DrawnSprites.SquareOutline, color, new Vector2(0, -52), new Vector2(13, 13));
            diamond.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        }

        private void BuildBar(Transform root) {
            const float y = -116f;
            UiFactory.Image(root, "Bar Border", null, Palette.Brown, new Vector2(0, y), new Vector2(BarWidth + 4, 13));
            UiFactory.Image(root, "Bar Background", null, Palette.DarkBrown, new Vector2(0, y), new Vector2(BarWidth, 9));

            var track = UiFactory.Node(root, "Bar Track", new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(BarWidth, 9));
            track.gameObject.AddComponent<RectMask2D>();
            _shimmer = UiFactory.Image(track, "Shimmer", DrawnSprites.Band, Palette.Amber * new Color(1, 1, 1, 0.8f), Vector2.zero, new Vector2(ShimmerWidth, 9)).rectTransform;

            var fill = UiFactory.Image(root, "Bar Fill", null, Palette.Amber, new Vector2(-BarWidth / 2f, y), new Vector2(0, 9));
            _fill = fill.rectTransform;
            _fill.pivot = new Vector2(0f, 0.5f);

            _tip = UiFactory.Image(root, "Bar Tip", DrawnSprites.Glow, new Color(1f, 0.96f, 0.86f, 0.9f), new Vector2(-BarWidth / 2f, y), new Vector2(26, 26)).rectTransform;
            _percent = UiFactory.Text(root, "Percent", GameFonts.Title, 21, Palette.Amber * new Color(1, 1, 1, 0.85f), new Vector2(0, y - 36), new Vector2(200, 30));
        }

        private void Update() {
            if (_shimmer.gameObject.activeSelf) {
                var travel = BarWidth + ShimmerWidth;
                var phase = Time.unscaledTime % ShimmerSeconds / ShimmerSeconds;
                _shimmer.anchoredPosition = new Vector2(phase * travel - travel / 2f, 0);
            }

            if (_mascot != null) {
                _mascot.anchoredPosition = new Vector2(0, 190 + FloatHeight * Mathf.Sin(Time.unscaledTime * FloatSpeed));
            }
        }
    }
}
