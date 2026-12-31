using System.Linq;
using Sincroniza.Client.Skins;
using Sincroniza.Core.Barrier;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using UnityEngine;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// Shows the HUD this copy chose. A HUD replaces the game's HUD atlas, its soul orb, or both; what it does not bring
/// stays the game's. Nobody else sees it. Until its images are downloaded the game's HUD stays.
/// </summary>
internal sealed class HudOwner : IVisualOwner
{
    private const string FrameName = "HUD_frame", OrbName = "Orb Full";

    private readonly SkinLibrary _library;
    private readonly ModSettings _settings;
    private readonly ChoiceOwner _choices;
    // The frame and the masks are drawn from the atlas; the soul orb is a sprite of its own.
    private readonly HudAtlases _atlases;
    private readonly RetryInterval _retries = new RetryInterval();
    private SkinChoice _loaded = SkinChoice.Default;
    private Texture2D _atlas, _orb;
    private Sprite _orbSprite;
    private tk2dSprite _frame;
    private Material[] _materials = new Material[0];
    private SpriteRenderer _orbRenderer;

    public HudOwner(SkinLibrary library, ModSettings settings, ChoiceOwner choices)
    {
        _library = library;
        _settings = settings;
        _choices = choices;
        _atlases = new HudAtlases(library, settings, choices);
    }

    public string Name => "hud";

    public string StateName => $"{_loaded}, atlas {(_atlas != null ? "own" : "game's")}, orb {(_orb != null ? "own" : "game's")}";

    /// <summary>The game's own HUD atlas, kept for what draws the original HUD while another is shown.</summary>
    public Texture OriginalAtlas { get; private set; }

    /// <summary>The game's own soul orb.</summary>
    public Sprite OriginalOrb { get; private set; }

    /// <summary>
    /// The atlas a mask of the waiting band is drawn from: the HUD of the player it stands for, or the game's own
    /// when that player has none here.
    /// </summary>
    public Texture MaskAtlas(MaskOwner owner)
    {
        SkinChoice hud = owner.Kind == MaskOwnerKind.Local ? _loaded
            : owner.Kind == MaskOwnerKind.Remote ? _choices.HudOf(owner.Player) : SkinChoice.Default;
        Texture atlas = _atlases.Atlas(hud);
        return atlas != null ? atlas : OriginalAtlas;
    }

    public void Tick()
    {
        _atlases.Tick();
        SkinChoice wanted = _settings.Hud;
        if (!wanted.IsDefault && !_library.HudSheets.Has(wanted))
        {
            // An entry the catalog lacks is not a request yet, so it is asked for as soon as a newer catalog lists it.
            if (_library.State.Huds.Lists(wanted) && !_library.IsDownloading(wanted) && _retries.TryAsk(wanted, Time.realtimeSinceStartup))
                _library.Want(wanted, DownloadPriority.OwnSkin);
            wanted = SkinChoice.Default;
        }
        if (wanted != _loaded) Load(wanted);
        Find();
        Apply();
    }

    public void Reset()
    {
        Unload();
        _loaded = SkinChoice.Default;
        _retries.Reset();
        Find();
        Apply();
        _atlases.Reset();
    }

    private void Load(SkinChoice choice)
    {
        Unload();
        _loaded = choice;
        if (choice.IsDefault) return;
        _atlas = _atlases.Atlas(choice);
        // The orb's size was checked by the site; any size draws at the game's orb size.
        _orb = _library.HudSheets.Decode(choice, CatalogFile.OrbFull, 0, 0);
    }

    private void Unload()
    {
        Texture2D orb = _orb;
        Sprite orbSprite = _orbSprite;
        _atlas = _orb = null;
        _orbSprite = null;
        // The game's HUD must let go of them before they are freed.
        Apply();
        // The atlas belongs to the decoded atlases, which free it when nobody has its HUD.
        if (orbSprite != null) Object.Destroy(orbSprite);
        if (orb != null) Object.Destroy(orb);
    }

    /// <summary>Finds the HUD's atlas material and soul orb, again whenever the game rebuilt them.</summary>
    private void Find()
    {
        if (LiveObject.Exists(_frame) && LiveObject.Exists(_orbRenderer)) return;
        GameObject hud = LiveObject.Exists(GameCameras.instance) ? GameCameras.instance.hudCanvas : null;
        if (!LiveObject.Exists(hud)) return;
        _frame = hud.GetComponentsInChildren<tk2dSprite>(true).FirstOrDefault(sprite => sprite.name == FrameName);
        _orbRenderer = hud.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(sprite => sprite.name == OrbName);
        if (LiveObject.Exists(_frame))
        {
            tk2dSpriteDefinition definition = _frame.GetCurrentSpriteDef();
            Renderer renderer = _frame.GetComponent<Renderer>();
            _materials = new[] { definition?.material, definition?.materialInst, renderer != null ? renderer.sharedMaterial : null }
                .Where(material => material != null).Distinct().ToArray();
            Texture current = _materials.Select(material => material.mainTexture).FirstOrDefault();
            if (OriginalAtlas == null && current != null && current != _atlas) OriginalAtlas = current;
        }
        if (LiveObject.Exists(_orbRenderer) && OriginalOrb == null && _orbRenderer.sprite != null && _orbRenderer.sprite != _orbSprite)
            OriginalOrb = _orbRenderer.sprite;
    }

    private void Apply()
    {
        Texture atlas = _atlas != null ? _atlas : OriginalAtlas;
        if (atlas != null)
            foreach (Material material in _materials.Where(material => material != null && material.mainTexture != atlas))
                material.mainTexture = atlas;
        if (!LiveObject.Exists(_orbRenderer) || OriginalOrb == null) return;
        if (_orb != null && _orbSprite == null) _orbSprite = OrbSprite(_orb, OriginalOrb);
        Sprite orb = _orbSprite != null ? _orbSprite : OriginalOrb;
        if (_orbRenderer.sprite != orb) _orbRenderer.sprite = orb;
    }

    /// <summary>The HUD's orb drawn over the game's: the same pivot and the same size on screen, whatever its pixels.</summary>
    public static Sprite OrbSprite(Texture2D texture, Sprite original)
    {
        Rect rect = original.rect;
        var pivot = new Vector2(original.pivot.x / rect.width, original.pivot.y / rect.height);
        float pixelsPerUnit = original.pixelsPerUnit * texture.width / rect.width;
        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), pivot, pixelsPerUnit);
    }
}
