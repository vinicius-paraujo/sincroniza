using System.Collections.Generic;
using Sincroniza.Core.Visuals;
using UnityEngine;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// The component on each knight body that supplies a skin's texture at the moment tk2d picks the material of a frame.
/// Each body has its own materials, so players never share a skin through the game's source assets.
/// </summary>
public sealed class VisualBody : MonoBehaviour
{
    private static bool s_registered;
    private readonly Dictionary<Material, Material> _materials = new Dictionary<Material, Material>();
    private tk2dSprite _sprite;
    private Renderer _renderer;
    private tk2dSpriteCollectionData _knight;
    private tk2dSpriteCollectionData _sprint;
    private VisualSheets _sheets;
    private SkinChoice _selected;

    public static void Register()
    {
        if (s_registered) return;
        s_registered = true;
        On.tk2dSprite.UpdateMaterial += UpdateMaterial;
    }

    private static void UpdateMaterial(On.tk2dSprite.orig_UpdateMaterial orig, tk2dSprite sprite)
    {
        VisualBody body = sprite.GetComponent<VisualBody>();
        if (!LiveObject.Exists(body) || !body.SetMaterial()) orig(sprite);
    }

    public static VisualBody Of(GameObject body)
    {
        VisualBody visual = body.GetComponent<VisualBody>();
        return LiveObject.Exists(visual) ? visual : body.AddComponent<VisualBody>();
    }

    /// <summary>Gives the body a skin, or the game's knight for the default, before the next rendered frame.</summary>
    public static void Apply(GameObject body, VisualSheets sheets, SkinChoice selected) => Of(body).Show(sheets, selected);

    public void Show(VisualSheets sheets, SkinChoice selected)
    {
        _sheets = sheets;
        _selected = sheets.Resolve(selected);
        if (!SetMaterial() && LiveObject.Exists(_renderer)) _renderer.sharedMaterial = SourceMaterial();
    }

    /// <summary>Whether the current frame belongs to a sprite collection other than the knight's and the sprint's.</summary>
    public bool InOtherCollection => Collection() != _knight && Collection() != _sprint;

    /// <summary>Whether the current frame keeps the game's sheet with this skin: another collection, or the sprint of a skin that did not draw it.</summary>
    public bool KeepsGameSheet(VisualSheets sheets, SkinChoice skin) =>
        InOtherCollection || (Collection() == _sprint && !sheets.HasSprint(skin));

    /// <summary>Whether the renderer uses this body's own material with the given skin's texture.</summary>
    public bool Shows(VisualSheets sheets, SkinChoice skin)
    {
        if (!LiveObject.Exists(_renderer) || _selected != skin || InOtherCollection) return false;
        Material material = _renderer.sharedMaterial;
        return LiveObject.Exists(material) && _materials.ContainsValue(material) && material.mainTexture == sheets.Texture(skin, Collection() == _sprint);
    }

    private void Awake()
    {
        _sprite = GetComponent<tk2dSprite>();
        _renderer = GetComponent<Renderer>();
        tk2dSpriteAnimator animator = GetComponent<tk2dSpriteAnimator>();
        if (!LiveObject.Exists(animator)) return;
        _knight = animator.GetClipByName("Idle")?.frames[0].spriteCollection.inst;
        _sprint = animator.GetClipByName("Sprint")?.frames[0].spriteCollection.inst;
    }

    private tk2dSpriteCollectionData Collection() => LiveObject.Exists(_sprite) ? _sprite.Collection?.inst : null;

    private Material SourceMaterial() => LiveObject.Exists(_sprite) ? _sprite.GetCurrentSpriteDef()?.materialInst : null;

    private bool SetMaterial()
    {
        if (!LiveObject.Exists(_sprite) || !LiveObject.Exists(_renderer) || _sheets == null) return false;
        tk2dSpriteCollectionData collection = Collection();
        Texture texture = collection == _knight ? _sheets.Texture(_selected, false)
            : collection == _sprint ? _sheets.Texture(_selected, true) : null;
        Material source = SourceMaterial();
        if (!LiveObject.Exists(texture) || !LiveObject.Exists(source)) return false;
        if (!_materials.TryGetValue(source, out Material material) || !LiveObject.Exists(material))
        {
            material = new Material(source);
            _materials[source] = material;
        }
        // tk2d selects a material on every sprite change. Supply the skin here so native effect
        // blocks can be replaced or cleared without ever exposing the original atlas.
        material.CopyPropertiesFromMaterial(source);
        material.mainTexture = texture;
        if (_renderer.sharedMaterial != material) _renderer.sharedMaterial = material;
        return true;
    }

    private void OnDestroy()
    {
        if (LiveObject.Exists(_renderer) && _materials.ContainsValue(_renderer.sharedMaterial)) _renderer.sharedMaterial = SourceMaterial();
        foreach (Material material in _materials.Values)
        {
            if (LiveObject.Exists(material)) Destroy(material);
        }
    }
}
