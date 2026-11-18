using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Ui
{
    // Unity's text has no letter spacing, so each letter is its own text in a row.
    public sealed class SpacedText
    {
        private readonly RectTransform _row;
        private readonly Font _font;
        private readonly int _size;
        private readonly Color _color;

        public SpacedText(Transform parent, string name, Font font, int size, Color color, Vector2 position, float spacing)
        {
            _font = font;
            _size = size;
            _color = color;
            _row = UiFactory.Node(parent, name, new Vector2(0.5f, 0.5f), position, new Vector2(0, size * 1.4f));
            var layout = _row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            _row.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        public RectTransform Rect => _row;

        public void Set(string text)
        {
            foreach (Transform child in _row) Object.Destroy(child.gameObject);
            foreach (var letter in text)
            {
                var piece = UiFactory.Text(_row, letter.ToString(), _font, _size, _color, Vector2.zero, Vector2.zero);
                piece.text = letter.ToString();
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_row);
        }
    }
}
