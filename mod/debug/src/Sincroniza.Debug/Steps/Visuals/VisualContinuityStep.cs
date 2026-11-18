using System.Collections;
using System.Collections.Generic;
using System.IO;
using Sincroniza.Client.Visuals;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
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
            var hero = HeroController.instance;
            var client = Object.FindObjectOfType<VisualClient>();
            var animator = GetComponent<tk2dSpriteAnimator>();
            var sprite = GetComponent<tk2dBaseSprite>();
            var renderer = GetComponent<Renderer>();
            var flash = GetComponent<SpriteFlash>();
            var block = new MaterialPropertyBlock();
            var rows = new List<string> { "visual,clip,frame,phase,textureMatches,materialPrivate,frameHeld,actualCollection,actualSprite,selected" };
            int immediateFailures = 0, renderedFailures = 0;
            hero.RelinquishControl();
            hero.StopAnimationControl();
            animator.Stop();
            var animatorEnabled = animator.enabled;
            // This traversal sets every frame explicitly; native animator ticks must not advance it between samples.
            animator.enabled = false;
            try
            {
                foreach (var visual in new byte[] { 1, 2, 0 })
                {
                    client.Choose(visual);
                    yield return null;
                    foreach (var name in new[] { "Idle", "Run", "Turn", "TurnToIdle", "Dash", "Dash To Idle", "Fall", "Land", "Slash", "Sprint", "Slug Idle", "Focus", "Double Jump" })
                    {
                        var clip = animator.GetClipByName(name);
                        if (clip == null) { Result = StepResult.Failed("missing clip " + name); yield break; }
                        for (var i = 0; i < clip.frames.Length; i++)
                        {
                            var frame = clip.frames[i];
                            sprite.SetSprite(frame.spriteCollection, frame.spriteId);
                            // Clearing the effects block must reveal the selected material immediately.
                            renderer.SetPropertyBlock(null);
                            var native = sprite.GetCurrentSpriteDef().materialInst;
                            var isKnight = frame.spriteCollection.inst == animator.GetClipByName("Idle").frames[0].spriteCollection.inst;
                            var isSprint = frame.spriteCollection.inst == animator.GetClipByName("Sprint").frames[0].spriteCollection.inst;
                            var expected = (isKnight || isSprint ? client.Sheets.Texture(visual, isSprint) : null) ?? native.mainTexture;
                            var matches = renderer.sharedMaterial.mainTexture == expected;
                            rows.Add($"{visual},{name},{i},write,{matches},{renderer.sharedMaterial != native},True,{sprite.Collection.inst.GetInstanceID()},{sprite.spriteId},{client.Selected}");
                            if (!matches) immediateFailures++;
                            flash.FlashShadowRecharge();
                            yield return new WaitForEndOfFrame();
                            renderer.GetPropertyBlock(block);
                            var effective = block.GetTexture(Shader.PropertyToID("_MainTex")) ?? renderer.sharedMaterial.mainTexture;
                            matches = effective == expected;
                            var held = sprite.Collection.inst == frame.spriteCollection.inst && sprite.spriteId == frame.spriteId;
                            rows.Add($"{visual},{name},{i},render,{matches},{renderer.sharedMaterial != native},{held},{sprite.Collection.inst.GetInstanceID()},{sprite.spriteId},{client.Selected}");
                            if (!matches || !held) renderedFailures++;
                            if (visual != 0 && (name == "Turn" || ((name == "Focus" || name == "Double Jump") && (i == 0 || i == clip.frames.Length - 1))))
                            {
                                var path = Path.Combine(folder, $"{name.ToLowerInvariant().Replace(' ', '-')}-{visual}-{i}.png");
                                if (File.Exists(path)) File.Delete(path);
                                ScreenCapture.CaptureScreenshot(path);
                                while (!File.Exists(path)) yield return null;
                            }
                            yield return null;
                        }
                    }
                }
                var detail = $"{rows.Count - 1} samples; {immediateFailures} immediate texture mismatches, {renderedFailures} rendered texture mismatches";
                Result = verify && (immediateFailures != 0 || renderedFailures != 0) ? StepResult.Failed(detail) : StepResult.Succeeded(detail);
            }
            finally
            {
                File.WriteAllLines(Path.Combine(folder, "continuity.csv"), rows);
                animator.enabled = animatorEnabled;
                client.Choose(2);
                animator.Play("Idle");
                hero.StartAnimationControl();
                hero.RegainControl();
            }
        }
        public void Begin(string folder, bool verify) => StartCoroutine(Run(folder, verify));
    }
}
