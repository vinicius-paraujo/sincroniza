using System.Collections;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Makes a downloaded skin look like one published without Sprint.png: the sprint image leaves the catalog
/// this copy holds, and the decoded sheets are freed so the next use reads the skin again.
/// </summary>
public sealed class DropSprintStep : IStep
{
    private readonly SkinChoice _visual;
    public DropSprintStep(SkinChoice visual) => _visual = visual;
    public string Description => $"treat skin {_visual} as published without its own sprint";
    public void Start() { }
    public StepResult Poll()
    {
        VisualDriver client = Object.FindObjectOfType<VisualDriver>();
        if (client == null) return StepResult.Waiting("waiting for the visuals client");
        CatalogVariant variant = client.Sheets.Catalog.Find(_visual);
        if (variant == null) return StepResult.Waiting($"waiting for a catalog that lists {_visual}");
        variant.Files.RemoveAll(file => file.Name == CatalogFile.Sprint);
        client.Sheets.Forget(choice => choice != _visual);
        client.Sheets.FilesChanged();
        return variant.HasSprint ? StepResult.Failed("the sprint image is still listed") : StepResult.Succeeded();
    }
}

/// <summary>
/// Wears a skin without its own sprint and checks every rendered frame: the knight's poses show the skin,
/// the sprint shows the game's own sheet, and the knight's poses show the skin again afterwards.
/// </summary>
public sealed class SprintFallbackStep : IStep
{
    private readonly SkinChoice _visual;
    private SprintFallbackProbe _probe;
    public SprintFallbackStep(SkinChoice visual) => _visual = visual;
    public string Description => $"skin {_visual} keeps the game's sprint sheet";
    public void Start() { }
    public StepResult Poll()
    {
        if (_probe == null)
        {
            VisualDriver client = Object.FindObjectOfType<VisualDriver>();
            if (HeroController.instance == null || client == null) return StepResult.Waiting("waiting for the knight and visuals client");
            if (client.Sheets.HasSprint(_visual)) return StepResult.Failed($"skin {_visual} still has its own sprint");
            if (!client.Sheets.Has(_visual)) return StepResult.Waiting($"waiting for the images of {_visual}");
            _probe = HeroController.instance.gameObject.AddComponent<SprintFallbackProbe>();
            _probe.Begin(client, _visual);
        }
        return _probe.Result ?? StepResult.Waiting(_probe.Current);
    }
}

public sealed class SprintFallbackProbe : MonoBehaviour
{
    private static readonly int MainTexture = Shader.PropertyToID("_MainTex");
    private VisualDriver _client;
    private SkinChoice _visual;
    private tk2dBaseSprite _sprite;
    private tk2dSpriteAnimator _animator;
    private Renderer _renderer;
    private int _samples;

    public StepResult Result { get; private set; }
    public string Current { get; private set; } = "starting";

    public void Begin(VisualDriver client, SkinChoice visual)
    {
        _client = client;
        _visual = visual;
        _sprite = GetComponent<tk2dBaseSprite>();
        _animator = GetComponent<tk2dSpriteAnimator>();
        _renderer = GetComponent<Renderer>();
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        HeroController hero = HeroController.instance;
        hero.RelinquishControl();
        hero.StopAnimationControl();
        _animator.Stop();
        try
        {
            _client.Choose(_visual);
            foreach ((string clip, bool skin) in new[] { ("Idle", true), ("Sprint", false), ("Idle", true) })
            {
                yield return Check(clip, skin);
                if (Result != null) yield break;
            }
            Result = StepResult.Succeeded($"{_samples} rendered frames: skin on the knight's poses, the game's sheet on the sprint");
        }
        finally
        {
            _animator.Play("Idle");
            hero.StartAnimationControl();
            hero.RegainControl();
        }
    }

    private IEnumerator Check(string clip, bool skin)
    {
        Current = $"{clip}: expecting the {(skin ? "skin" : "game's sheet")}";
        tk2dSpriteAnimationFrame frame = _animator.GetClipByName(clip).frames[0];
        _sprite.SetSprite(frame.spriteCollection, frame.spriteId);
        // The choice reaches the body through the client's next Update.
        yield return null;
        float until = Time.unscaledTime + 0.6f;
        while (Time.unscaledTime < until)
        {
            yield return new WaitForEndOfFrame();
            var block = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(block);
            Texture shown = block.GetTexture(MainTexture) ?? _renderer.sharedMaterial.mainTexture;
            Texture expected = skin ? _client.Sheets.Texture(_visual, false) : _sprite.GetCurrentSpriteDef().materialInst.mainTexture;
            if (expected == null || shown != expected || _client.Selected != _visual)
            {
                Result = StepResult.Failed($"{Current}: shown {shown?.name ?? "nothing"}, expected {expected?.name ?? "nothing"}, wearing {_client.Selected}");
                yield break;
            }
            _samples++;
        }
    }
}
