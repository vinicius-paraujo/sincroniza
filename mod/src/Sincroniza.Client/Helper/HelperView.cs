using Sincroniza.Core.Helper;
using UnityEngine;

namespace Sincroniza.Client.Helper
{
    /// <summary>
    /// The Helper on screen: the Crystal Flyer in its hard hat, flapping through its four flying frames, drawn
    /// in front of the knight it carries and turned the way it flies.
    /// </summary>
    public sealed class HelperView
    {
        // The frames' own scale and where, in each, the flyer's origin is: they differ in size, and the game draws
        // every frame around that origin, so placing each by it keeps the body still while the wings beat.
        private const float PixelsPerUnit = 64f;
        private static readonly (string Name, float X, float Y)[] Frames = {
            ("fly0000", 74f, 133f), ("fly0001", 77f, 129f), ("fly0002", 75f, 130f), ("fly0003", 79f, 131f),
        };
        private const float FramesPerSecond = 14f;

        private static Sprite[] _sprites;

        private readonly GameObject _object;
        private readonly SpriteRenderer _renderer;
        private float _clock;
        private float _lastX;
        private bool _facingRight;

        public HelperView()
        {
            _object = new GameObject("Sincroniza Helper");
            Object.DontDestroyOnLoad(_object);
            _renderer = _object.AddComponent<SpriteRenderer>();
            // Above the knight, so the knight hangs behind the crystals it is held by.
            _renderer.sortingOrder = 50;
        }

        public bool Ready => Load() != null;

        public void Show(HelperPose pose, float seconds)
        {
            var sprites = Load();
            if (sprites == null) return;
            _clock += seconds;
            _renderer.sprite = sprites[(int)(_clock * FramesPerSecond) % sprites.Length];
            // The frames face left; flying right, the Helper turns round, and it keeps facing that way while it
            // hovers instead of flipping back and forth on the spot.
            var dx = pose.HelperX - _lastX;
            if (Mathf.Abs(dx) > 0.01f) _facingRight = dx > 0f;
            _lastX = pose.HelperX;
            _renderer.flipX = _facingRight;
            var hero = HeroController.instance;
            var z = hero != null ? hero.transform.position.z - 0.05f : 0f;
            _object.transform.position = new Vector3(pose.HelperX, pose.HelperY, z);
            _object.SetActive(true);
        }

        public void Hide()
        {
            if (_object != null) _object.SetActive(false);
        }

        public void Destroy()
        {
            if (_object != null) Object.Destroy(_object);
        }

        private static Sprite[] Load()
        {
            if (_sprites != null) return _sprites;
            var loaded = new Sprite[Frames.Length];
            for (var i = 0; i < Frames.Length; i++)
            {
                var (name, x, y) = Frames[i];
                var texture = Texture(name);
                if (texture == null) return null;
                // Sprite pivots are measured from the bottom left, the frames' origins from the top left.
                loaded[i] = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(x / texture.width, 1f - y / texture.height), PixelsPerUnit);
            }
            return _sprites = loaded;
        }

        private static Texture2D Texture(string name)
        {
            using (var stream = typeof(HelperView).Assembly.GetManifestResourceStream($"Sincroniza.Helper.{name}.png"))
            {
                if (stream == null) return null;
                var bytes = new byte[stream.Length];
                stream.Read(bytes, 0, bytes.Length);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                return texture.LoadImage(bytes) ? texture : null;
            }
        }
    }
}
