using Sincroniza.Core.Visuals;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Sincroniza.Client.Visuals;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

public sealed class VisualContinuityStep : IStep
{
    private readonly string _folder;
    private readonly bool _verify;
    private VisualContinuityProbe _probe;
    public VisualContinuityStep(string folder, bool verify) { _folder = folder; _verify = verify; }
    public string Description => "inspect complete body animation sequences at the material write and rendered frame";
    public void Start() { }
    public StepResult Poll()
    {
        if (_probe == null)
        {
            if (HeroController.instance == null) return StepResult.Waiting("waiting for the knight");
            _probe = HeroController.instance.gameObject.AddComponent<VisualContinuityProbe>();
            _probe.Begin(_folder, _verify);
        }
        return _probe.Result ?? StepResult.Waiting("checking animation frames and native flashes");
    }
}

public sealed class VisualContinuityProbe : MonoBehaviour
{
    public StepResult Result { get; private set; }
    private IEnumerator Run(string folder, bool verify)
    {
        Directory.CreateDirectory(folder);
        HeroController hero = HeroController.instance;
        VisualDriver client = Object.FindObjectOfType<VisualDriver>();
        tk2dSpriteAnimator animator = GetComponent<tk2dSpriteAnimator>();
        tk2dBaseSprite sprite = GetComponent<tk2dBaseSprite>();
        Renderer renderer = GetComponent<Renderer>();
        SpriteFlash flash = GetComponent<SpriteFlash>();
        var block = new MaterialPropertyBlock();
        var rows = new List<string> { "visual,clip,frame,phase,textureMatches,materialPrivate,frameHeld,actualCollection,actualSprite,selected" };
        int immediateFailures = 0, renderedFailures = 0;
        hero.RelinquishControl();
        hero.StopAnimationControl();
        animator.Stop();
        bool animatorEnabled = animator.enabled;
        // This traversal sets every frame explicitly; native animator ticks must not advance it between samples.
        animator.enabled = false;
        try
        {
            foreach (SkinChoice visual in new[] { new SkinChoice(1, 1), new SkinChoice(2, 1), SkinChoice.Default })
            {
                client.Choose(visual);
                yield return null;
                foreach (string name in new[] { "Idle", "Run", "Turn", "TurnToIdle", "Dash", "Dash To Idle", "Fall", "Land", "Slash", "Sprint", "Slug Idle", "Focus", "Double Jump" })
                {
                    tk2dSpriteAnimationClip clip = animator.GetClipByName(name);
                    if (clip == null) { Result = StepResult.Failed("missing clip " + name); yield break; }
                    for (int i = 0; i < clip.frames.Length; i++)
                    {
                        tk2dSpriteAnimationFrame frame = clip.frames[i];
                        sprite.SetSprite(frame.spriteCollection, frame.spriteId);
                        // Clearing the effects block must reveal the selected material immediately.
                        renderer.SetPropertyBlock(null);
                        Material native = sprite.GetCurrentSpriteDef().materialInst;
                        bool isKnight = frame.spriteCollection.inst == animator.GetClipByName("Idle").frames[0].spriteCollection.inst;
                        bool isSprint = frame.spriteCollection.inst == animator.GetClipByName("Sprint").frames[0].spriteCollection.inst;
                        Texture expected = (isKnight || isSprint ? client.Sheets.Texture(visual, isSprint) : null) ?? native.mainTexture;
                        bool matches = renderer.sharedMaterial.mainTexture == expected;
                        rows.Add($"{visual},{name},{i},write,{matches},{renderer.sharedMaterial != native},True,{sprite.Collection.inst.GetInstanceID()},{sprite.spriteId},{client.Selected}");
                        if (!matches) immediateFailures++;
                        flash.FlashShadowRecharge();
                        yield return new WaitForEndOfFrame();
                        renderer.GetPropertyBlock(block);
                        Texture effective = block.GetTexture(Shader.PropertyToID("_MainTex")) ?? renderer.sharedMaterial.mainTexture;
                        matches = effective == expected;
                        bool held = sprite.Collection.inst == frame.spriteCollection.inst && sprite.spriteId == frame.spriteId;
                        rows.Add($"{visual},{name},{i},render,{matches},{renderer.sharedMaterial != native},{held},{sprite.Collection.inst.GetInstanceID()},{sprite.spriteId},{client.Selected}");
                        if (!matches || !held) renderedFailures++;
                        if (!visual.IsDefault && (name == "Turn" || ((name == "Focus" || name == "Double Jump") && (i == 0 || i == clip.frames.Length - 1))))
                        {
                            string path = Path.Combine(folder, $"{name.ToLowerInvariant().Replace(' ', '-')}-{visual}-{i}.png");
                            if (File.Exists(path)) File.Delete(path);
                            ScreenCapture.CaptureScreenshot(path);
                            while (!File.Exists(path)) yield return null;
                        }
                        yield return null;
                    }
                }
            }
            string detail = $"{rows.Count - 1} samples; {immediateFailures} immediate texture mismatches, {renderedFailures} rendered texture mismatches";
            Result = verify && (immediateFailures != 0 || renderedFailures != 0) ? StepResult.Failed(detail) : StepResult.Succeeded(detail);
        }
        finally
        {
            File.WriteAllLines(Path.Combine(folder, "continuity.csv"), rows);
            animator.enabled = animatorEnabled;
            client.Choose(new SkinChoice(2, 1));
            animator.Play("Idle");
            hero.StartAnimationControl();
            hero.RegainControl();
        }
    }
    public void Begin(string folder, bool verify) => StartCoroutine(Run(folder, verify));
}
