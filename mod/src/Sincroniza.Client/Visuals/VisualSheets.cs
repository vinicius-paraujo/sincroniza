using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Visuals;
using UnityEngine;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// The skins this game can draw: the ones built into the mod and the ones from the skin pack, which the
/// installer places in the Skins folder next to the mod.
/// </summary>
public sealed class VisualSheets
{
    public const string PackFolderName = "Skins";
    private const string ManifestName = "skin.json";
    private readonly Dictionary<byte, Texture2D[]> _sheets = new Dictionary<byte, Texture2D[]>();
    private readonly Dictionary<byte, Texture2D> _previews = new Dictionary<byte, Texture2D>();
    private readonly Dictionary<byte, SkinManifest> _pack = new Dictionary<byte, SkinManifest>();
    private readonly Dictionary<byte, string> _folders = new Dictionary<byte, string>();
    private readonly HashSet<byte> _broken = new HashSet<byte>();
    // Two idle skins cover browsing back and forth in the menu without keeping the whole pack decoded.
    private readonly SkinResidency _residency = new SkinResidency(2);
    private readonly ILog _log;
    public IReadOnlyList<byte> Available { get; }

    public VisualSheets(ILog log)
    {
        _log = log;
        var available = new List<byte> { VisualCatalog.Default };
        foreach (byte id in VisualCatalog.Bundled)
        {
            if (id == VisualCatalog.Default) continue;
            if (TryAdd(id, name => Embedded(id, name), VisualCatalog.Key(id))) available.Add(id);
        }
        string pack = Path.Combine(Path.GetDirectoryName(typeof(VisualSheets).Assembly.Location) ?? ".", PackFolderName);
        PackInstalled = Directory.Exists(pack);
        if (PackInstalled) available.AddRange(LoadPack(pack));
        Available = available.AsReadOnly();
        foreach (byte id in available) TryPreview(id);
    }

    /// <summary>Whether the skin pack folder exists, even if none of its skins could be loaded.</summary>
    public bool PackInstalled { get; }
    public bool IsCommunity(byte id) => _pack.ContainsKey(id);
    public SkinManifest Manifest(byte id) => _pack.TryGetValue(id, out SkinManifest manifest) ? manifest : null;
    public bool Has(byte id) => id == VisualCatalog.Default || _sheets.ContainsKey(id) || _folders.ContainsKey(id);
    public byte Resolve(byte id) => Has(id) ? id : VisualCatalog.Default;

    /// <summary>Whether the skin is installed but its sheets could not be decoded.</summary>
    public bool IsBroken(byte id) => _broken.Contains(id);

    /// <summary>The skins someone in the room wears; their sheets are never unloaded.</summary>
    public Func<ICollection<byte>> Worn { get; set; } = () => new byte[0];

    public Texture Texture(byte id, bool sprint)
    {
        if (_folders.TryGetValue(id, out string folder)) Resident(id, folder);
        return _sheets.TryGetValue(id, out Texture2D[] sheets) ? sheets[sprint ? 1 : 0] : null;
    }

    private void Resident(byte id, string folder)
    {
        _residency.Touch(id);
        if (_sheets.ContainsKey(id) || _broken.Contains(id)) return;
        // A sheet that passed the check at start can still fail to decode; the player then keeps the default look.
        if (!TryAdd(id, name => PackFile(folder, name), Path.GetFileName(folder)))
        {
            _broken.Add(id);
            _residency.Forget(id);
            return;
        }
        _log.Info($"Skin {id} sheets loaded.");
        foreach (byte idle in _residency.Evict(Worn()))
        {
            if (!_sheets.TryGetValue(idle, out Texture2D[] sheets)) continue;
            _sheets.Remove(idle);
            foreach (Texture2D sheet in sheets) UnityEngine.Object.Destroy(sheet);
            _log.Info($"Skin {idle} sheets unloaded; nobody wears it.");
        }
    }
    public Texture Preview(byte id) => _previews.TryGetValue(id, out Texture2D preview) ? preview : null;

    private IEnumerable<byte> LoadPack(string folder)
    {
        var loaded = new List<byte>();
        foreach (string skin in Directory.GetDirectories(folder).OrderBy(path => path, StringComparer.Ordinal))
        {
            string label = Path.GetFileName(skin);
            SkinManifest manifest;
            try
            {
                manifest = JsonConvert.DeserializeObject<SkinManifest>(File.ReadAllText(Path.Combine(skin, ManifestName)));
            }
            catch (Exception error)
            {
                _log.Warn($"Skin {label} is unavailable: its {ManifestName} could not be read ({error.Message}).");
                continue;
            }
            string problem = manifest == null ? "the manifest is empty" : manifest.Problem();
            if (problem != null) { _log.Warn($"Skin {label} is unavailable: {problem}."); continue; }
            byte id = (byte)manifest.Id;
            // An ID belongs to one skin forever, so two folders claiming it means the pack is broken.
            if (_pack.ContainsKey(id)) { _log.Warn($"Skin {label} is unavailable: id {id} is already used."); continue; }
            // Decoding waits until someone uses the skin; here only the sheets' size and format are checked.
            if (!Checked(skin, "Knight", 4096, 4096, label) || !Checked(skin, "Sprint", 512, 1024, label)) continue;
            _folders.Add(id, skin);
            _pack.Add(id, manifest);
            loaded.Add(id);
        }
        _log.Info($"Skin pack: {loaded.Count} skins loaded from {folder}.");
        return loaded.OrderBy(id => id);
    }

    private bool Checked(string folder, string name, int width, int height, string label)
    {
        try
        {
            byte[] header = new byte[33];
            using (Stream stream = PackFile(folder, name))
            {
                if (stream == null) { _log.Warn($"Skin {label} is unavailable: {name}.png is missing."); return false; }
                if (stream.Read(header, 0, header.Length) == header.Length && AtlasHeader.Fits(header, width, height)) return true;
            }
            _log.Warn($"Skin {label} is unavailable: {name}.png must be an 8-bit RGBA PNG in the game's proportion, up to {width} pixels wide.");
        }
        catch (Exception error)
        {
            _log.Warn($"Skin {label} is unavailable: {error.Message}");
        }
        return false;
    }

    private bool TryAdd(byte id, Func<string, Stream> open, string label)
    {
        Texture2D knight = null, sprint = null;
        try
        {
            knight = Load(open, "Knight", 4096, 4096);
            sprint = Load(open, "Sprint", 512, 1024);
            // Both atlases are required so changing collection cannot expose a missing sheet.
            if (knight != null && sprint != null)
            {
                _sheets.Add(id, new[] { knight, sprint });
                return true;
            }
            _log.Warn($"Skin {label} is unavailable: Knight.png and Sprint.png are both required.");
        }
        catch (Exception error)
        {
            _log.Warn($"Skin {label} is unavailable: {error.Message}");
        }
        if (knight != null) UnityEngine.Object.Destroy(knight);
        if (sprint != null) UnityEngine.Object.Destroy(sprint);
        return false;
    }

    private void TryPreview(byte id)
    {
        try
        {
            Texture2D preview = _folders.TryGetValue(id, out string folder)
                ? Load(name => PackFile(folder, name), "Preview", 0, 0)
                : Load(name => Embedded(id, name), "Preview", 0, 0);
            if (preview != null) _previews.Add(id, preview);
        }
        catch (Exception error)
        {
            _log.Warn($"Skin {id} preview is unavailable: {error.Message}");
        }
    }

    private static Stream Embedded(byte id, string name) =>
        typeof(VisualSheets).Assembly.GetManifestResourceStream($"Sincroniza.Visuals.{VisualCatalog.Key(id)}.{name}.png");

    private static Stream PackFile(string folder, string name)
    {
        string path = Path.Combine(folder, name + ".png");
        return File.Exists(path) ? File.OpenRead(path) : null;
    }

    private static Texture2D Load(Func<string, Stream> open, string name, int width, int height)
    {
        using (Stream stream = open(name))
        {
            if (stream == null) return null;
            using (var bytes = new MemoryStream())
            {
                stream.CopyTo(bytes);
                byte[] png = bytes.ToArray();
                if (width > 0 && !AtlasHeader.Fits(png, width, height)) throw new InvalidDataException($"Invalid {name} atlas size or format.");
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
