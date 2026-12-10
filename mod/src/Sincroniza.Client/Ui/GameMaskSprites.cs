using System.Linq;
using UnityEngine;

namespace Sincroniza.Client.Ui;

/// <summary>
/// The health mask the game draws in its own HUD, full and empty. They are read from the installed game at
/// run time, so the mod ships no copy of the artwork.
/// </summary>
public static class GameMaskSprites
{
    private static tk2dSpriteDefinition s_full;
    private static tk2dSpriteDefinition s_empty;
    private static tk2dSpriteAnimationClip s_refill;

    /// <summary>The full mask, or null while the HUD does not exist yet.</summary>
    public static tk2dSpriteDefinition Full => s_full ??= Load("Health Idle");

    /// <summary>The empty mask, or null while the HUD does not exist yet.</summary>
    public static tk2dSpriteDefinition Empty => s_empty ??= Load("Health Empty");

    /// <summary>The HUD's animation of an empty mask filling up, or null while the HUD does not exist yet.</summary>
    public static tk2dSpriteAnimationClip Refill => s_refill ??= Clip("Health Refill");

    // The HUD shows these clips for a full and an empty slot; both rest on their first frame.
    private static tk2dSpriteDefinition Load(string clipName)
    {
        tk2dSpriteAnimationClip clip = Clip(clipName);
        if (clip == null || clip.frames.Length == 0) return null;
        return Definition(clip.frames[0]);
    }

    public static tk2dSpriteDefinition Definition(tk2dSpriteAnimationFrame frame) =>
        frame.spriteCollection.inst.spriteDefinitions[frame.spriteId];

    private static tk2dSpriteAnimationClip Clip(string clipName)
    {
        GameObject hud = GameCameras.instance != null ? GameCameras.instance.hudCanvas : null;
        tk2dSpriteAnimator animator = hud != null
            ? hud.GetComponentsInChildren<tk2dSpriteAnimator>(true).FirstOrDefault(a => a.name == "Health 1")
            : null;
        return animator?.Library?.clips.FirstOrDefault(c => c.name == clipName);
    }
}
