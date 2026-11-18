using System;
using System.Collections.Generic;
using System.IO;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Visuals;
using UnityEngine;

namespace Sincroniza.Client.Visuals
{
    public sealed class VisualSheets
    {
        private readonly Dictionary<byte, Texture2D[]> _sheets = new Dictionary<byte, Texture2D[]>();
        private readonly Dictionary<byte, Texture2D> _previews = new Dictionary<byte, Texture2D>();
        public IReadOnlyList<byte> Available { get; }

        public VisualSheets(ILog log)
        {
            var available = new List<byte> { VisualCatalog.Default };
            foreach (var id in VisualCatalog.All)
            {
                if (id == VisualCatalog.Default) continue;
                Texture2D knight = null, sprint = null;
                try
                {
                    knight = Load(id, "Knight", 4096, 4096);
                    sprint = Load(id, "Sprint", 512, 1024);
                    // Both atlases are required so changing collection cannot expose a missing sheet.
                    if (knight != null && sprint != null)
                    {
                        _sheets.Add(id, new[] { knight, sprint });
                        available.Add(id);
                        continue;
                    }
                }
                catch (Exception error)
                {
                    log.Warn($"Visual {VisualCatalog.Key(id)} is unavailable: {error.Message}");
                }
                if (knight != null) UnityEngine.Object.Destroy(knight);
                if (sprint != null) UnityEngine.Object.Destroy(sprint);
            }
            Available = available.AsReadOnly();
            foreach (var id in available)
            {
                try
                {
                    var preview = Load(id, "Preview", 0, 0);
                    if (preview != null) _previews.Add(id, preview);
                }
                catch (Exception error)
                {
                    log.Warn($"Visual {VisualCatalog.Key(id)} preview is unavailable: {error.Message}");
                }
            }
        }

        public byte Resolve(byte id) => id == VisualCatalog.Default || _sheets.ContainsKey(id) ? id : VisualCatalog.Default;
        public Texture Texture(byte id, bool sprint) => _sheets.TryGetValue(id, out var sheets) ? sheets[sprint ? 1 : 0] : null;
        public Texture Preview(byte id) => _previews.TryGetValue(id, out var preview) ? preview : null;

        private static Texture2D Load(byte id, string name, int width, int height)
        {
            var resource = $"Sincroniza.Visuals.{VisualCatalog.Key(id)}.{name}.png";
            using (var stream = typeof(VisualSheets).Assembly.GetManifestResourceStream(resource))
            {
                if (stream == null) return null;
                using (var bytes = new MemoryStream())
                {
                    stream.CopyTo(bytes);
                    var png = bytes.ToArray();
                    if (width > 0 && !AtlasHeader.Matches(png, width, height)) throw new InvalidDataException($"Invalid {name} atlas header.");
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    try
                    {
                        if (!texture.LoadImage(png, true)) throw new InvalidDataException($"Invalid {name} PNG.");
                        if (!AtlasHeader.Matches(png, texture.width, texture.height)) throw new InvalidDataException($"Invalid {name} PNG format.");
                        texture.wrapMode = TextureWrapMode.Clamp;
                        return texture;
                    }
                    catch
                    {
                        UnityEngine.Object.Destroy(texture);
                        throw;
                    }
                }
            }
        }
    }
}
