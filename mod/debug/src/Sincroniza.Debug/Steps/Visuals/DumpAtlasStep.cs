using System.IO;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

// Saves the texture of a knight animation frame as PNG, so preview tools can work from the installed game.
public sealed class DumpAtlasStep : IStep
{
    private readonly string _folder, _clip;

    public DumpAtlasStep(string folder, string clip)
    {
        _folder = folder; _clip = clip;
    }

    public string Description => $"dump the atlas of {_clip}";

    public void Start() { }

    public StepResult Poll()
    {
        tk2dSpriteAnimationClip clip = HeroController.instance?.GetComponent<tk2dSpriteAnimator>()?.GetClipByName(_clip);
        if (clip == null || clip.frames.Length == 0) return StepResult.Failed($"no clip {_clip}");
        tk2dSpriteAnimationFrame frame = clip.frames[0];
        Texture source = frame.spriteCollection.inst.spriteDefinitions[frame.spriteId].material.mainTexture;
        // Game textures are not readable, so the atlas is copied through the GPU.
        var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture previous = RenderTexture.active;
        Graphics.Blit(source, target);
        RenderTexture.active = target;
        var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        copy.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(target);
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, source.name + ".png");
        File.WriteAllBytes(path, copy.EncodeToPNG());
        Object.Destroy(copy);
        return StepResult.Succeeded(path);
    }
}
