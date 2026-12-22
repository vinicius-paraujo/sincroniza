using System.Collections.Generic;
using Sincroniza.Client.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Spectating.Presentation;

// The dream border: the edges of the screen darken softly, with particles rising only there so the arena stays clear.
public sealed class DreamVignette : MonoBehaviour
{
    private const int ParticleCount = 36;
    private const float Edge = 110f;
    private const float Width = 1920f;
    private const float Height = 1080f;

    private static readonly Color EdgeColor = new Color(0.02f, 0.016f, 0.04f, 1f);

    private readonly List<Particle> _particles = new List<Particle>();
    private CanvasGroup _group;
    private float _targetAlpha;

    public static DreamVignette Create()
    {
        Canvas canvas = UiFactory.Canvas("Sincroniza Dream Vignette", sortingOrder: 48);
        DreamVignette vignette = canvas.gameObject.AddComponent<DreamVignette>();
        vignette.Build(canvas.transform);
        return vignette;
    }

    public void Show() => _targetAlpha = 1f;

    public void Hide() => _targetAlpha = 0f;

    public bool Hidden => _group.alpha <= 0f;

    private void Build(Transform root)
    {
        _group = root.GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;

        Image rim = UiFactory.Image(root, "Rim", DrawnSprites.EdgeShade, EdgeColor, Vector2.zero, Vector2.zero);
        RectTransform rect = rim.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.sizeDelta = Vector2.zero;

        for (int i = 0; i < ParticleCount; i++)
        {
            Image image = UiFactory.Image(root, "Particle", DrawnSprites.Dot, Palette.LilacWhite, Vector2.zero, Vector2.one * 8f);
            var particle = new Particle(image.rectTransform, image);
            particle.Respawn(Random.value);
            _particles.Add(particle);
        }
    }

    private void Update()
    {
        _group.alpha = Mathf.MoveTowards(_group.alpha, _targetAlpha, 1.5f * Time.unscaledDeltaTime);
        if (_group.alpha <= 0f) return;
        foreach (Particle particle in _particles) particle.Advance(Time.unscaledDeltaTime);
    }

    private sealed class Particle
    {
        private readonly RectTransform _rect;
        private readonly UnityEngine.UI.Image _image;
        private float _speed;
        private float _life;
        private float _age;

        public Particle(RectTransform rect, UnityEngine.UI.Image image)
        {
            _rect = rect;
            _image = image;
        }

        public void Respawn(float progress)
        {
            // A point inside the border band, on any side of the screen.
            int side = Random.Range(0, 4);
            float along = Random.value;
            float depth = Random.value * Edge;
            float x = side == 0 ? depth : side == 1 ? Width - depth : along * Width;
            float y = side == 2 ? depth : side == 3 ? Height - depth : along * Height;
            _rect.anchoredPosition = new Vector2(x - Width / 2f, y - Height / 2f);
            _rect.sizeDelta = Vector2.one * Random.Range(4f, 9f);
            _speed = Random.Range(18f, 40f);
            _life = Random.Range(2.5f, 5f);
            _age = progress * _life;
        }

        public void Advance(float delta)
        {
            _age += delta;
            if (_age >= _life)
            {
                Respawn(0f);
                return;
            }

            _rect.anchoredPosition += Vector2.up * (_speed * delta);
            float fade = Mathf.Sin(Mathf.PI * _age / _life);
            _image.color = new Color(Palette.LilacWhite.r, Palette.LilacWhite.g, Palette.LilacWhite.b, 0.7f * fade);
        }
    }
}
