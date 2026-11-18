using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Ui
{
    /// <summary>
    /// Builds the few interface elements the mod draws, in a 1920 × 1080 reference layout that scales
    /// with the screen like the game's own interface.
    /// </summary>
    public static class UiFactory
    {
        public static Canvas Canvas(string name, int sortingOrder)
        {
            var host = new GameObject(name);
            Object.DontDestroyOnLoad(host);

            var canvas = host.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = host.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            host.AddComponent<CanvasGroup>();
            return canvas;
        }

        public static RectTransform Node(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var node = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            node.SetParent(parent, false);
            node.anchorMin = node.anchorMax = anchor;
            node.pivot = new Vector2(0.5f, 0.5f);
            node.anchoredPosition = position;
            node.sizeDelta = size;
            return node;
        }

        public static Image Image(Transform parent, string name, Sprite sprite, Color color, Vector2 position, Vector2 size)
        {
            var image = Node(parent, name, new Vector2(0.5f, 0.5f), position, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static Text Text(Transform parent, string name, Font font, int size, Color color, Vector2 position, Vector2 box)
        {
            var text = Node(parent, name, new Vector2(0.5f, 0.5f), position, box).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }
    }
}
