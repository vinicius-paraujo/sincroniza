using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using UnityEngine;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// The skins this game can draw: the game's own knight, and every catalog skin whose images are in the cache.
/// Sheets are decoded when someone wears or browses a skin; previews only while the menu shows them or their
/// neighbours.
/// </summary>
public sealed class VisualSheets
{
    private readonly Dictionary<SkinChoice, Texture2D[]> _sheets = new Dictionary<SkinChoice, Texture2D[]>();
    private readonly Dictionary<SkinChoice, Texture2D> _previews = new Dictionary<SkinChoice, Texture2D>();
    private readonly HashSet<SkinChoice> _broken = new HashSet<SkinChoice>();
    // Whether each skin has all its images here; asked every frame, so the disk is read only after a change.
    private readonly Dictionary<SkinChoice, bool> _ready = new Dictionary<SkinChoice, bool>();
    private SkinCatalog _catalog = SkinCatalog.Empty;
    // Two idle skins cover browsing back and forth in the menu without keeping the whole catalog decoded.
    private readonly SkinResidency _residency = new SkinResidency(2);
    private readonly SkinCache _cache;
    private readonly ILog _log;
    private readonly Texture2D _defaultPreview;

    public VisualSheets(SkinCache cache, ILog log)
    {
        _cache = cache;
        _log = log;
        _defaultPreview = TryLoad(() => typeof(VisualSheets).Assembly.GetManifestResourceStream("Sincroniza.Visuals.default.Preview.png"), "Preview", 0, 0, "default");
    }

    /// <summary>The catalog the skins come from; replaced on the game's thread when the site sends a new one.</summary>
    public SkinCatalog Catalog
    {
        get => _catalog;
        set
        {
            _catalog = value;
            _ready.Clear();
        }
    }

    /// <summary>A download ended, so a skin may have become ready.</summary>
    public void FilesChanged() => _ready.Clear();

    /// <summary>The skins someone in the room wears; their sheets are never unloaded.</summary>
    public Func<ICollection<SkinChoice>> Worn { get; set; } = () => new SkinChoice[0];

    public CatalogVariant Variant(SkinChoice choice) => Catalog.Find(choice);

    /// <summary>Whether the skin can be drawn now: the game's knight, or a listed skin with all its images here.</summary>
    public bool Has(SkinChoice choice)
    {
        if (choice.IsDefault) return true;
        if (_ready.TryGetValue(choice, out bool ready)) return ready;
        CatalogVariant variant = Catalog.Find(choice);
        return _ready[choice] = variant != null && SkinFiles.Ready(variant, _cache);
    }

    public SkinChoice Resolve(SkinChoice choice) => Has(choice) ? choice : SkinChoice.Default;

    /// <summary>Whether the skin is downloaded but its sheets could not be decoded.</summary>
    public bool IsBroken(SkinChoice choice) => _broken.Contains(choice);

    /// <summary>Whether the skin draws its own sprint; without it the sprint keeps the game's sheet.</summary>
    public bool HasSprint(SkinChoice choice) => !choice.IsDefault && Catalog.Find(choice)?.HasSprint == true;

    public Texture Texture(SkinChoice choice, bool sprint)
    {
        if (choice.IsDefault || !Has(choice)) return null;
        Resident(choice);
        return _sheets.TryGetValue(choice, out Texture2D[] sheets) ? sheets[sprint ? 1 : 0] : null;
    }

    /// <summary>The portrait of a skin, or null while it is not downloaded.</summary>
    public Texture Preview(SkinChoice choice)
    {
        if (choice.IsDefault) return _defaultPreview;
        if (_previews.TryGetValue(choice, out Texture2D preview)) return preview;
        CatalogFile file = Catalog.Find(choice)?.File(CatalogFile.Preview);
        if (file == null || !_cache.Has(file.Sha256)) return null;
        preview = TryLoad(() => Open(file), "Preview", 0, 0, choice.ToString());
        if (preview != null) _previews[choice] = preview;
        return preview;
    }

    /// <summary>Frees every decoded preview except those named, so only the browsed rows stay in memory.</summary>
    public void KeepPreviews(ICollection<SkinChoice> kept)
    {
        foreach (SkinChoice idle in _previews.Keys.Where(choice => !kept.Contains(choice)).ToList())
        {
            UnityEngine.Object.Destroy(_previews[idle]);
            _previews.Remove(idle);
        }
    }

    /// <summary>Frees what belongs to skins the catalog no longer lists.</summary>
    public void Forget(Func<SkinChoice, bool> listed)
    {
        foreach (SkinChoice gone in _sheets.Keys.Where(choice => !listed(choice)).ToList()) Unload(gone);
        KeepPreviews(_previews.Keys.Where(listed).ToList());
        _broken.RemoveWhere(choice => !listed(choice));
    }

    /// <summary>
    /// Decodes one image of a downloaded variant, or null when it lacks the image or the image is invalid. A
    /// non-zero native size is checked as an atlas: the native proportion, at most that size. The caller owns
    /// the texture.
    /// </summary>
    public Texture2D Decode(SkinChoice choice, string name, int nativeWidth, int nativeHeight)
    {
        CatalogFile file = Has(choice) ? Catalog.Find(choice)?.File(name) : null;
        return file == null ? null : TryLoad(() => Open(file), name, nativeWidth, nativeHeight, choice.ToString());
    }

    private void Resident(SkinChoice choice)
    {
        _residency.Touch(choice);
        if (_sheets.ContainsKey(choice) || _broken.Contains(choice)) return;
        CatalogVariant variant = Catalog.Find(choice);
        Texture2D knight = TryLoad(() => Open(variant.File(CatalogFile.Knight)), "Knight", 4096, 4096, choice.ToString());
        Texture2D sprint = knight == null || !variant.HasSprint ? null : TryLoad(() => Open(variant.File(CatalogFile.Sprint)), "Sprint", 512, 1024, choice.ToString());
        // A skin that fails to decode keeps the default look. One without its own sprint has no sprint sheet
        // here: the body then shows the game's sprint, as it does for collections no skin replaces.
        if (knight == null || (variant.HasSprint && sprint == null))
        {
            if (knight != null) UnityEngine.Object.Destroy(knight);
            _broken.Add(choice);
            _residency.Forget(choice);
            return;
        }
        _sheets.Add(choice, new[] { knight, sprint });
        _log.Info($"Skin {choice} sheets loaded.");
        foreach (SkinChoice idle in _residency.Evict(Worn()))
        {
            Unload(idle);
            _log.Info($"Skin {idle} sheets unloaded; nobody wears it.");
        }
    }

    private void Unload(SkinChoice choice)
    {
        _residency.Forget(choice);
        if (!_sheets.TryGetValue(choice, out Texture2D[] sheets)) return;
        _sheets.Remove(choice);
        foreach (Texture2D sheet in sheets) UnityEngine.Object.Destroy(sheet);
    }

    private Stream Open(CatalogFile file) => file == null ? null : File.OpenRead(_cache.PathOf(file.Sha256));

    private Texture2D TryLoad(Func<Stream> open, string name, int width, int height, string label)
    {
        try
        {
            return Load(open, name, width, height);
        }
        catch (Exception error)
        {
            _log.Warn($"Skin {label} {name} is unavailable: {error.Message}");
            return null;
        }
    }

    private static Texture2D Load(Func<Stream> open, string name, int width, int height)
    {
        using (Stream stream = open())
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
