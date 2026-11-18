using System.IO;
using UnityEngine;

namespace Sincroniza.Client.Loading
{
    /// <summary>
    /// Loads an image embedded in the mod's assembly as a sprite.
    /// </summary>
    public static class EmbeddedSprite
    {
        /// <returns>The sprite, or null when the resource is missing or cannot be decoded.</returns>
        public static Sprite Load(string resource)
        {
            using (var stream = typeof(EmbeddedSprite).Assembly.GetManifestResourceStream(resource))
            {
                if (stream == null)
                {
                    return null;
                }

                var bytes = new byte[stream.Length];
                stream.Read(bytes, 0, bytes.Length);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                if (!texture.LoadImage(bytes))
                {
                    return null;
                }

                return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            }
        }
    }
}
