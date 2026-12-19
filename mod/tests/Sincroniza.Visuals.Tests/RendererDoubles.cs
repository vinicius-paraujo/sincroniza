using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

// These doubles model material assignment and block precedence only. Game scenarios check Unity itself.
namespace UnityEngine
{
    public class Object
    {
        public bool Destroyed;
        public static void Destroy(Object value)
        {
            value.Destroyed = true;
            if (value is Component component)
                component.GetType().GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(component, null);
        }
    }
    public class Component : Object
    {
        public GameObject gameObject;
        public T GetComponent<T>() where T : Component => gameObject.GetComponent<T>();
    }
    public class MonoBehaviour : Component { }
    public class GameObject
    {
        private readonly List<Component> _components = new List<Component>();
        public T GetComponent<T>() where T : Component => _components.OfType<T>().FirstOrDefault();
        public T AddComponent<T>() where T : Component, new()
        {
            var component = new T { gameObject = this };
            _components.Add(component);
            typeof(T).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(component, null);
            return component;
        }
    }
    public class Texture : Object { }
    public class Material : Object
    {
        public Texture mainTexture;
        public float Flash;
        public Material() { }
        public Material(Material source) => CopyPropertiesFromMaterial(source);
        public void CopyPropertiesFromMaterial(Material source) { mainTexture = source.mainTexture; Flash = source.Flash; }
    }
    public class Renderer : Component
    {
        private Material _material;
        public Action<Material> Assigned;
        public Dictionary<string, object> Block = new Dictionary<string, object>();
        public Material sharedMaterial { get => _material; set { _material = value; Assigned?.Invoke(value); } }
        public Texture Effective => Block.TryGetValue("_MainTex", out object texture) ? (Texture)texture : _material.mainTexture;
    }
}
public class tk2dSpriteCollectionData
{
    public tk2dSpriteCollectionData inst => this;
    public tk2dSpriteDefinition Definition;
}
public class tk2dSpriteDefinition { public UnityEngine.Material materialInst; }
public class tk2dSprite : UnityEngine.Component
{
    public tk2dSpriteCollectionData Collection;
    public tk2dSpriteDefinition GetCurrentSpriteDef() => Collection?.Definition;
    public void SetFrame(tk2dSpriteCollectionData collection)
    {
        Collection = collection;
        On.tk2dSprite.Select(this, sprite => sprite.GetComponent<UnityEngine.Renderer>().sharedMaterial = sprite.GetCurrentSpriteDef().materialInst);
    }
}
public class tk2dSpriteAnimator : UnityEngine.Component
{
    public readonly Dictionary<string, Clip> Clips = new Dictionary<string, Clip>();
    public Clip GetClipByName(string name) => Clips.TryGetValue(name, out Clip clip) ? clip : null;
    public class Clip { public Frame[] frames; }
    public class Frame { public tk2dSpriteCollectionData spriteCollection; }
}
namespace On
{
    public static class tk2dSprite
    {
        public delegate void orig_UpdateMaterial(global::tk2dSprite sprite);
        public delegate void hook_UpdateMaterial(orig_UpdateMaterial orig, global::tk2dSprite sprite);
        public static event hook_UpdateMaterial UpdateMaterial;
        public static void Select(global::tk2dSprite sprite, orig_UpdateMaterial orig)
        {
            if (UpdateMaterial == null) orig(sprite); else UpdateMaterial(orig, sprite);
        }
    }
}
namespace Sincroniza.Client.Visuals
{
    public sealed class VisualSheets
    {
        private readonly Dictionary<Sincroniza.Core.Visuals.SkinChoice, UnityEngine.Texture[]> _textures = new Dictionary<Sincroniza.Core.Visuals.SkinChoice, UnityEngine.Texture[]>();
        public void Add(Sincroniza.Core.Visuals.SkinChoice id) => _textures.Add(id, new[] { new UnityEngine.Texture(), new UnityEngine.Texture() });
        // A skin published without Sprint.png: no sprint sheet of its own.
        public void AddWithoutSprint(Sincroniza.Core.Visuals.SkinChoice id) => _textures.Add(id, new[] { new UnityEngine.Texture(), null });
        public bool HasSprint(Sincroniza.Core.Visuals.SkinChoice id) => _textures.TryGetValue(id, out UnityEngine.Texture[] textures) && textures[1] != null;
        public Sincroniza.Core.Visuals.SkinChoice Resolve(Sincroniza.Core.Visuals.SkinChoice id) => _textures.ContainsKey(id) ? id : Sincroniza.Core.Visuals.SkinChoice.Default;
        public UnityEngine.Texture Texture(Sincroniza.Core.Visuals.SkinChoice id, bool sprint) => _textures.TryGetValue(id, out UnityEngine.Texture[] textures) ? textures[sprint ? 1 : 0] : null;
    }
}
