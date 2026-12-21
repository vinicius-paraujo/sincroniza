using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Writes where each piece of the game's HUD sits on its textures: every tk2d sprite and Unity sprite under the
/// HUD canvas, and every frame of the health clips. The skins tooling builds HUD previews from it.
/// </summary>
public sealed class HudLayoutStep : IStep
{
    private readonly string _path;
    public HudLayoutStep(string folder) => _path = Path.Combine(folder, "hud-layout.txt");
    public string Description => $"write the HUD layout to {Path.GetFileName(_path)}";
    public void Start() { }

    public StepResult Poll()
    {
        GameObject hud = GameCameras.instance != null ? GameCameras.instance.hudCanvas : null;
        if (hud == null) return StepResult.Waiting("waiting for the HUD");
        var lines = new List<string>();
        foreach (tk2dBaseSprite sprite in hud.GetComponentsInChildren<tk2dBaseSprite>(true))
            lines.Add($"tk2d\t{PathOf(sprite.transform)}\t{Local(sprite.transform)}\t{Describe(sprite.Collection, sprite.spriteId)}");
        foreach (SpriteRenderer renderer in hud.GetComponentsInChildren<SpriteRenderer>(true))
        {
            Sprite s = renderer.sprite;
            string texture = s == null || s.texture == null ? "-" : $"{s.texture.name}\t{s.texture.width}x{s.texture.height}\t{Rect(s.textureRect)}";
            lines.Add($"unity\t{PathOf(renderer.transform)}\t{Local(renderer.transform)}\t{(s == null ? "-" : s.name)}\t{texture}");
        }
        foreach (tk2dSpriteAnimator animator in hud.GetComponentsInChildren<tk2dSpriteAnimator>(true))
            foreach (tk2dSpriteAnimationClip clip in animator.Library?.clips ?? new tk2dSpriteAnimationClip[0])
                for (int i = 0; i < (clip.frames?.Length ?? 0); i++)
                    lines.Add($"clip\t{PathOf(animator.transform)}\t{clip.name}\t{i}\t{Describe(clip.frames[i].spriteCollection, clip.frames[i].spriteId)}");
        Directory.CreateDirectory(Path.GetDirectoryName(_path));
        File.WriteAllLines(_path, lines.Distinct().ToArray());
        return StepResult.Succeeded($"{lines.Count} lines");
    }

    private static string Describe(tk2dSpriteCollectionData collection, int id)
    {
        if (collection == null || collection.inst == null || id < 0 || id >= collection.inst.spriteDefinitions.Length) return "-";
        tk2dSpriteCollectionData data = collection.inst;
        tk2dSpriteDefinition def = data.spriteDefinitions[id];
        Texture texture = def.material != null ? def.material.mainTexture : null;
        string size = texture == null ? "-" : $"{texture.width}x{texture.height}";
        string uvs = def.uvs == null ? "-" : string.Join(" ", def.uvs.Select(uv => $"{F(uv.x)},{F(uv.y)}").ToArray());
        return $"{data.name}\t{(texture == null ? "-" : texture.name)}\t{size}\t{def.name}\tflipped={def.flipped}\tuvs={uvs}\tbounds={F(def.boundsData[1].x)},{F(def.boundsData[1].y)}";
    }

    private static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    private static string Local(Transform t) => $"{F(t.localPosition.x)},{F(t.localPosition.y)}";
    private static string Rect(Rect r) => $"{F(r.x)},{F(r.y)},{F(r.width)},{F(r.height)}";
    private static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
}
