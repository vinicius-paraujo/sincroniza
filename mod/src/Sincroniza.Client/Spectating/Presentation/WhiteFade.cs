using Sincroniza.Client.Ui;
using UnityEngine;

namespace Sincroniza.Client.Spectating.Presentation
{
    // A soft white veil: the entry clears through it, and a switch to a distant player hides the camera jump.
    public sealed class WhiteFade : MonoBehaviour
    {
        private CanvasGroup _group;
        private float _speed;
        private float _target;

        public static WhiteFade Create()
        {
            var canvas = UiFactory.Canvas("Sincroniza White Fade", sortingOrder: 50);
            var fade = canvas.gameObject.AddComponent<WhiteFade>();
            fade.Build(canvas.transform);
            return fade;
        }

        public bool Covering => _group.alpha >= 1f;

        /// <param name="seconds">How long the veil takes to clear.</param>
        public void ClearFromWhite(float seconds)
        {
            _group.alpha = 1f;
            FadeTo(0f, seconds);
        }

        public void FadeTo(float alpha, float seconds)
        {
            _target = alpha;
            _speed = seconds > 0f ? 1f / seconds : float.MaxValue;
        }

        private void Build(Transform root)
        {
            _group = root.GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            var veil = UiFactory.Image(root, "Veil", DrawnSprites.Glow, Color.white, Vector2.zero, Vector2.zero);
            veil.sprite = null;
            veil.color = Color.Lerp(Color.white, Palette.LilacWhite, 0.5f);
            var rect = veil.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
        }

        private void Update()
        {
            if (_group.alpha != _target) _group.alpha = Mathf.MoveTowards(_group.alpha, _target, _speed * Time.unscaledDeltaTime);
        }
    }
}
