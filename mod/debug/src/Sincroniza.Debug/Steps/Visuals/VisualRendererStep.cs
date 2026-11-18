using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using Sincroniza.Client.Visuals;
using Sincroniza.Debug.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Sincroniza.Debug.Steps
{
    public sealed class VisualRendererStep : IStep
    {
        private readonly string _folder;
        private VisualRendererProbe _probe;

        public VisualRendererStep(string folder) { _folder = folder; }
        public string Description => "keep the chosen texture across renderer changes without losing native effects";
        public void Start() { }
        public StepResult Poll()
        {
            if (_probe == null)
            {
                var hero = HeroController.instance;
                var client = Object.FindObjectOfType<VisualClient>();
                if (hero == null || client == null) return StepResult.Waiting("waiting for the player and visuals client");
                _probe = hero.gameObject.AddComponent<VisualRendererProbe>();
                _probe.Begin(client, _folder);
            }
            return _probe.Result ?? StepResult.Waiting(_probe.Current);
        }
    }

    public sealed class VisualRendererProbe : MonoBehaviour
    {
        private static readonly int MainTexture = Shader.PropertyToID("_MainTex");
        private static readonly int FlashAmount = Shader.PropertyToID("_FlashAmount");
        private static readonly int FlashColor = Shader.PropertyToID("_FlashColor");
        private static readonly FieldInfo NativeBlock = typeof(SpriteFlash).GetField("block", BindingFlags.Instance | BindingFlags.NonPublic);
        private MaterialPropertyBlock _actual;
        private readonly List<string> _rows = new List<string> { "frame,case,visual,sprint,textureMatches,effectMatches,flashAmount,expectedFlashAmount,colorMatches" };
        private VisualClient _client;
        private Renderer _renderer;
        private tk2dBaseSprite _sprite;
        private tk2dSpriteAnimator _animator;
        private SpriteFlash _flash;
        private string _folder;
        private int _checks;

        public StepResult Result { get; private set; }
        public string Current { get; private set; }

        public void Begin(VisualClient client, string folder)
        {
            _client = client;
            _folder = folder;
            Directory.CreateDirectory(folder);
            _renderer = GetComponent<Renderer>();
            _sprite = GetComponent<tk2dBaseSprite>();
            _animator = GetComponent<tk2dSpriteAnimator>();
            _flash = GetComponent<SpriteFlash>();
            _actual = new MaterialPropertyBlock();
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            var hero = HeroController.instance;
            var definition = _sprite.GetCurrentSpriteDef();
            var material = definition.materialInst;
            var replacement = new Material(material);
            var flashEnabled = _flash.enabled;
            hero.RelinquishControl();
            hero.StopAnimationControl();
            _animator.Stop();
            _flash.enabled = false;
            try
            {
                _client.Choose(0);
                yield return null;
                yield return new WaitForEndOfFrame();
                foreach (var visual in new byte[] { 1, 2 })
                {
                    _client.Choose(visual);
                    Pose("Idle");
                    // Selection reaches VisualBody through the client's next Update.
                    yield return null;
                    yield return Check("selected", visual, false, null, null, true);
                    if (Result != null) yield break;

                    var foreign = new MaterialPropertyBlock();
                    foreign.SetFloat(FlashAmount, 0.37f);
                    foreign.SetColor(FlashColor, new Color(0.2f, 0.7f, 0.9f, 1f));
                    yield return Check("replace-block", visual, false, () => _renderer.SetPropertyBlock(foreign), foreign);
                    if (Result != null) yield break;
                    yield return Check("clear-block", visual, false, () => _renderer.SetPropertyBlock(null));
                    if (Result != null) yield break;
                    yield return Check("replace-source-material", visual, false, () =>
                    {
                        definition = _sprite.GetCurrentSpriteDef();
                        material = definition.materialInst;
                        definition.materialInst = replacement;
                        _sprite.ForceBuild();
                    });
                    if (Result != null) yield break;
                    yield return Check("native-flash", visual, false, () =>
                    {
                        _flash.enabled = true;
                        _flash.flash(Color.white, 0.45f, 0.15f, 0.35f, 0.55f);
                    }, nativeEffect: true, capture: true);
                    if (Result != null) yield break;
                    yield return Check("native-disable", visual, false, () => _flash.enabled = false,
                        nativeEffect: true);
                    if (Result != null) yield break;
                    definition.materialInst = material;
                    _sprite.ForceBuild();
                    yield return Check("sprint-atlas", visual, true, () => Pose("Sprint"));
                    if (Result != null) yield break;
                    yield return Check("knight-atlas", visual, false, () => Pose("Idle"), capture: true);
                    if (Result != null) yield break;
                }
                _client.Choose(0);
                yield return null;
                yield return Check("default", 0, false, null);
                if (Result != null) yield break;
                _client.Choose(2);
                Result = StepResult.Succeeded($"{_checks} renderer cases, {_rows.Count - 1} end-of-frame samples; textures and effect properties preserved");
            }
            finally
            {
                File.WriteAllLines(Path.Combine(_folder, "renderer.csv"), _rows);
                definition.materialInst = material;
                _sprite.ForceBuild();
                Object.Destroy(replacement);
                _flash.enabled = flashEnabled;
                _animator.Play("Idle");
                hero.StartAnimationControl();
                hero.RegainControl();
            }
        }

        private void Pose(string clip)
        {
            var frame = _animator.GetClipByName(clip).frames[0];
            _sprite.SetSprite(frame.spriteCollection, frame.spriteId);
        }

        private IEnumerator Check(string name, byte visual, bool sprint, Action change,
            MaterialPropertyBlock foreign = null, bool capture = false, bool nativeEffect = false)
        {
            Current = $"visual {visual}: {name}";
            change?.Invoke();
            // Native effect requests update their private block before Update submits it to the renderer.
            yield return null;
            var until = Time.unscaledTime + 0.6f;
            do
            {
                // Sample rendered frames, after both native Update writers and VisualBody.LateUpdate.
                yield return new WaitForEndOfFrame();
                _renderer.GetPropertyBlock(_actual);
                var expected = _client.Sheets.Texture(visual, sprint) ?? _sprite.GetCurrentSpriteDef().material.mainTexture;
                var effective = _actual.GetTexture(MainTexture) ?? _renderer.sharedMaterial.mainTexture;
                var textureMatches = _client.Selected == visual && (visual == 0 || _client.Sheets.Texture(visual, sprint) != null)
                    && effective == expected;
                var effect = nativeEffect ? (MaterialPropertyBlock)NativeBlock.GetValue(_flash) : foreign;
                var colorMatches = effect == null || Vector4.Distance(_actual.GetColor(FlashColor), effect.GetColor(FlashColor)) < 0.0001f;
                var effectMatches = effect == null || (Mathf.Abs(_actual.GetFloat(FlashAmount) - effect.GetFloat(FlashAmount)) < 0.0001f
                    && colorMatches);
                _rows.Add(string.Join(",", Time.frameCount, name, visual, sprint, textureMatches, effectMatches,
                    _actual.GetFloat(FlashAmount).ToString("R", CultureInfo.InvariantCulture),
                    effect?.GetFloat(FlashAmount).ToString("R", CultureInfo.InvariantCulture), colorMatches));
                if (!textureMatches || !effectMatches)
                {
                    yield return Capture($"failure-{visual}-{name}");
                    Result = StepResult.Failed($"{Current}: texture matches {textureMatches}, effect properties match {effectMatches}");
                    yield break;
                }
                yield return null;
            } while (Time.unscaledTime < until);
            if (capture) yield return Capture($"visual-{visual}-{name}");
            _checks++;
        }

        private IEnumerator Capture(string name)
        {
            var path = Path.Combine(_folder, name + ".png");
            if (File.Exists(path)) File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            while (!File.Exists(path)) yield return null;
        }
    }
}
