using System;
using UnityEngine;

namespace Sincroniza.Client.Ui {
    /// <summary>
    /// Simple shapes drawn in code, so the mod ships no image files.
    /// </summary>
    public static class DrawnSprites {
        private static Sprite _band;
        private static Sprite _glow;
        private static Sprite _maskFilled;
        private static Sprite _maskOutline;
        private static Sprite _fadeIn;
        private static Sprite _squareOutline;

        /// <summary>A horizontal band that fades out at both ends.</summary>
        public static Sprite Band => _band ? _band : _band = Draw(256, 4, (x, y) => {
            var edge = Math.Min(x, 1 - x);
            return Mathf.Clamp01(edge / 0.22f);
        });

        /// <summary>A soft round glow, brightest in the centre.</summary>
        public static Sprite Glow => _glow ? _glow : _glow = Draw(128, 128, (x, y) => {
            var distance = Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f)) * 2f;
            return Mathf.Pow(Mathf.Clamp01(1 - distance), 2f);
        });

        /// <summary>A mask shape, filled, for a player who arrived.</summary>
        public static Sprite MaskFilled => _maskFilled ? _maskFilled : _maskFilled = Draw(48, 62, (x, y) => Mask(x, y, filled: true));

        /// <summary>A mask shape, outlined, for a player still on the way.</summary>
        public static Sprite MaskOutline => _maskOutline ? _maskOutline : _maskOutline = Draw(48, 62, (x, y) => Mask(x, y, filled: false));

        /// <summary>A horizontal line that is transparent on the left and solid on the right.</summary>
        public static Sprite FadeIn => _fadeIn ? _fadeIn : _fadeIn = Draw(256, 4, (x, y) => x);

        /// <summary>The outline of a square, turned into a diamond by rotating it.</summary>
        public static Sprite SquareOutline => _squareOutline ? _squareOutline : _squareOutline = Draw(32, 32, (x, y) =>
            Math.Min(Math.Min(x, 1 - x), Math.Min(y, 1 - y)) < 0.16f ? 1f : 0f);

        // An egg shape, wider at the top like the game's masks.
        private static float Mask(float x, float y, bool filled) {
            var dx = (x - 0.5f) / 0.46f;
            var dy = (y - 0.52f) / (y > 0.52f ? 0.46f : 0.5f);
            var radius = Mathf.Sqrt(dx * dx + dy * dy);
            if (radius > 1f) return 0f;
            return filled || radius > 0.78f ? 1f : 0f;
        }

        private static Sprite Draw(int width, int height, Func<float, float, float> alpha) {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (var y = 0; y < height; y++) {
                for (var x = 0; x < width; x++) {
                    var a = alpha((x + 0.5f) / width, (y + 0.5f) / height);
                    texture.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            }

            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f));
        }
    }
}
