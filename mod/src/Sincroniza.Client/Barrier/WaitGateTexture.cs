using System.Linq;
using UnityEngine;

namespace Sincroniza.Client.Barrier
{
    /// <summary>
    /// A texture one unit tall in Sincroniza's orange whose alpha draws the gate: a bright core that fades softly to the
    /// sides, faint vertical streaks, and ends that dissolve instead of cutting off.
    /// </summary>
    internal static class WaitGateTexture
    {
        private const int Width = 32;
        private const int Height = 128;
        private static readonly Color Orange = new Color(1f, 0.55f, 0.1f);
        private static readonly Color Pale = new Color(1f, 0.9f, 0.65f);
        private static Sprite _sprite;

        /// <summary>Width over height of the sprite, so a scale can turn it into any size.</summary>
        public static float Aspect => (float)Width / Height;

        public static Sprite Sprite()
        {
            if (_sprite != null) return _sprite;
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var random = new System.Random(7);
            var streaks = new float[Width];
            for (var x = 0; x < Width; x++) streaks[x] = 0.75f + 0.25f * (float)random.NextDouble();

            for (var y = 0; y < Height; y++)
            {
                var v = (y + 0.5f) / Height;
                var ends = Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) / 0.12f);
                for (var x = 0; x < Width; x++)
                {
                    var u = ((x + 0.5f) / Width - 0.5f) * 2f;
                    var core = Mathf.Exp(-u * u / 0.02f);
                    var halo = Mathf.Exp(-u * u / 0.18f) * 0.45f;
                    var alpha = Mathf.Clamp01((core + halo) * streaks[x]) * ends;
                    // The core turns pale so the centre of the gate shines.
                    var colour = Color.Lerp(Orange, Pale, core);
                    colour.a = alpha;
                    texture.SetPixel(x, y, colour);
                }
            }
            texture.Apply();
            _sprite = UnityEngine.Sprite.Create(texture, new Rect(0, 0, Width, Height), new Vector2(0.5f, 0.5f), Height, 0, SpriteMeshType.FullRect);
            return _sprite;
        }
    }
}
