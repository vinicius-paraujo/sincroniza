using Sincroniza.Client.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Loading
{
    /// <summary>
    /// The Sincroniza loading screen: the mascot over the name and an amber glint running along a bar on black.
    /// The API's progress advances in uneven jumps and stalls while scenes load, so the bar shows activity, not a figure.
    /// It covers the Modding API's bar while the API preloads scenes.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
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
        private RectTransform _shimmer;

        public static LoadingScreen Create(string name, Sprite mascot)
        {
            var canvas = UiFactory.Canvas("Sincroniza Loading Screen", SortingOrder);
            var screen = canvas.gameObject.AddComponent<LoadingScreen>();
            screen.Build(canvas.transform, name, mascot);
            return screen;
        }

        public float Alpha
        {
            get => _group.alpha;
            set => _group.alpha = value;
        }

        private void Build(Transform root, string name, Sprite mascot)
        {
            _group = root.GetComponent<CanvasGroup>();
            _group.blocksRaycasts = false;

            var black = UiFactory.Image(root, "Background", null, Color.black, Vector2.zero, new Vector2(4000, 4000));
            black.raycastTarget = false;
            UiFactory.Image(root, "Glow", DrawnSprites.Glow, Palette.Amber * new Color(1, 1, 1, 0.10f), new Vector2(0, 20), new Vector2(1100, 800));

            if (mascot != null)
            {
                var height = 270f;
                var width = height * mascot.rect.width / mascot.rect.height;
                _mascot = UiFactory.Image(root, "Mascot", mascot, Color.white, new Vector2(0, 190), new Vector2(width, height)).rectTransform;
            }

            BuildName(root, name);
            BuildBar(root);
        }

        // Unity's text has no letter spacing, so each letter is its own text in a row.
        private static void BuildName(Transform root, string name)
        {
            var row = UiFactory.Node(root, "Name", new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(1200, 70));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = LetterSpacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            foreach (var letter in name.ToUpperInvariant())
            {
                var text = UiFactory.Text(row, letter.ToString(), GameFonts.Title, 58, Palette.LilacWhite, Vector2.zero, Vector2.zero);
                text.text = letter.ToString();
            }
        }

        private void BuildBar(Transform root)
        {
            // Close to the name now that nothing sits between them.
            const float y = -72f;
            UiFactory.Image(root, "Bar Border", null, Palette.Brown, new Vector2(0, y), new Vector2(BarWidth + 4, 13));
            UiFactory.Image(root, "Bar Background", null, Palette.DarkBrown, new Vector2(0, y), new Vector2(BarWidth, 9));

            var track = UiFactory.Node(root, "Bar Track", new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(BarWidth, 9));
            track.gameObject.AddComponent<RectMask2D>();
            _shimmer = UiFactory.Image(track, "Shimmer", DrawnSprites.Band, Palette.Amber * new Color(1, 1, 1, 0.8f), Vector2.zero, new Vector2(ShimmerWidth, 9)).rectTransform;
        }

        private void Update()
        {
            var travel = BarWidth + ShimmerWidth;
            var phase = Time.unscaledTime % ShimmerSeconds / ShimmerSeconds;
            _shimmer.anchoredPosition = new Vector2(phase * travel - travel / 2f, 0);

            if (_mascot != null)
            {
                _mascot.anchoredPosition = new Vector2(0, 190 + FloatHeight * Mathf.Sin(Time.unscaledTime * FloatSpeed));
            }
        }
    }
}
