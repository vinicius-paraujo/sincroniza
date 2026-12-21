using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Ui;

/// <summary>
/// Draws one of the game's tk2d sprites in the UI. The sprite's own mesh is used, so atlas regions stored
/// rotated still come out upright.
/// </summary>
public sealed class GameSpriteGraphic : MaskableGraphic
{
    private tk2dSpriteDefinition _definition;
    private float _unitsPerPixel;
    private tk2dSpriteAnimationClip _clip;
    private tk2dSpriteDefinition _rest;
    private float _clipStart;

    /// <summary>Another atlas laid out like the sprite's own, drawn in its place; null draws the sprite's own.</summary>
    public Texture Atlas { get; set; }

    public override Texture mainTexture => Atlas != null ? Atlas : _definition?.material.mainTexture ?? base.mainTexture;

    /// <summary>
    /// Shows a sprite centred in the box. Sprites given the same <paramref name="unitsPerPixel"/> keep the
    /// sizes they have relative to each other in the game.
    /// </summary>
    public void Show(tk2dSpriteDefinition definition, float unitsPerPixel)
    {
        _clip = null;
        SetDefinition(definition, unitsPerPixel);
    }

    /// <summary>Plays a clip once at its own frame rate, then rests on <paramref name="rest"/>.</summary>
    public void Play(tk2dSpriteAnimationClip clip, tk2dSpriteDefinition rest, float unitsPerPixel)
    {
        _clip = clip;
        _rest = rest;
        _clipStart = Time.unscaledTime;
        SetDefinition(GameMaskSprites.Definition(clip.frames[0]), unitsPerPixel);
    }

    // Unscaled time keeps the animation running while the game is slowed or paused around a fight.
    private void Update()
    {
        if (_clip == null) return;
        int frame = Mathf.FloorToInt((Time.unscaledTime - _clipStart) * _clip.fps);
        if (frame >= _clip.frames.Length)
        {
            Show(_rest, _unitsPerPixel);
            return;
        }
        tk2dSpriteDefinition definition = GameMaskSprites.Definition(_clip.frames[frame]);
        if (definition != _definition) SetDefinition(definition, _unitsPerPixel);
    }

    private void SetDefinition(tk2dSpriteDefinition definition, float unitsPerPixel)
    {
        _definition = definition;
        _unitsPerPixel = unitsPerPixel;
        SetAllDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (_definition == null || _unitsPerPixel <= 0f) return;

        Vector3 centre = _definition.untrimmedBoundsData[0];
        for (int i = 0; i < _definition.positions.Length; i++)
        {
            Vector3 position = (_definition.positions[i] - centre) / _unitsPerPixel;
            mesh.AddVert(new Vector3(position.x, position.y), color, _definition.uvs[i]);
        }
        for (int i = 0; i < _definition.indices.Length; i += 3)
        {
            mesh.AddTriangle(_definition.indices[i], _definition.indices[i + 1], _definition.indices[i + 2]);
        }
    }
}
