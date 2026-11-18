using System.Collections.Generic;
using UnityEngine;

namespace Sincroniza.Client.Visuals
{
    public sealed class VisualBody : MonoBehaviour
    {
        private static bool _registered;
        private readonly Dictionary<Material, Material> _materials = new Dictionary<Material, Material>();
        private tk2dSprite _sprite;
        private Renderer _renderer;
        private tk2dSpriteCollectionData _knight;
        private tk2dSpriteCollectionData _sprint;
        private VisualSheets _sheets;
        private byte _selected;

        public static void Register()
        {
            if (_registered) return;
            _registered = true;
            On.tk2dSprite.UpdateMaterial += UpdateMaterial;
        }

        private static void UpdateMaterial(On.tk2dSprite.orig_UpdateMaterial orig, tk2dSprite sprite)
        {
            var body = sprite.GetComponent<VisualBody>();
            if (body == null || !body.SetMaterial()) orig(sprite);
        }

        public static void Apply(GameObject body, VisualSheets sheets, byte selected)
        {
            var visual = body.GetComponent<VisualBody>() ?? body.AddComponent<VisualBody>();
            selected = sheets.Resolve(selected);
            if (visual._sheets == sheets && visual._selected == selected) return;
            visual._sheets = sheets;
            visual._selected = selected;
            // Selection and pooled-body rebinding must take effect before the next rendered frame.
            if (!visual.SetMaterial() && visual._renderer != null)
                visual._renderer.sharedMaterial = visual._sprite?.GetCurrentSpriteDef()?.materialInst;
        }

        private void Awake()
        {
            _sprite = GetComponent<tk2dSprite>();
            _renderer = GetComponent<Renderer>();
            var animator = GetComponent<tk2dSpriteAnimator>();
            _knight = animator?.GetClipByName("Idle")?.frames[0].spriteCollection.inst;
            _sprint = animator?.GetClipByName("Sprint")?.frames[0].spriteCollection.inst;
        }

        private bool SetMaterial()
        {
            if (_sprite == null || _renderer == null || _sheets == null) return false;
            var collection = _sprite.Collection?.inst;
            var texture = collection == _knight ? _sheets.Texture(_selected, false)
                : collection == _sprint ? _sheets.Texture(_selected, true) : null;
            var source = _sprite.GetCurrentSpriteDef()?.materialInst;
            if (texture == null || source == null) return false;
            if (!_materials.TryGetValue(source, out var material))
            {
                material = new Material(source);
                _materials.Add(source, material);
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
            if (_renderer != null && _materials.ContainsValue(_renderer.sharedMaterial))
                _renderer.sharedMaterial = _sprite?.GetCurrentSpriteDef()?.materialInst;
            foreach (var material in _materials.Values) Destroy(material);
        }
    }
}
