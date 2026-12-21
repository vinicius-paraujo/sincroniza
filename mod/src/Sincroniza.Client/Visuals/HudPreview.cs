using System.Collections.Generic;
using System.Linq;
using Sincroniza.Client.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// The game's own HUD as the menu shows it: the frame, the soul orb and five full masks, laid out as the HUD lays
/// them out and drawn from the game's atlas even while another HUD is shown.
/// </summary>
internal sealed class HudPreview : MonoBehaviour
{
    private const int Masks = 5;
    private GameSpriteGraphic _frame;
    private readonly List<GameSpriteGraphic> _masks = new List<GameSpriteGraphic>();
    private Image _orb;

    public static HudPreview Create(Transform parent, MenuBox box)
    {
        RectTransform node = UiFactory.Node(parent, "HudPreview", Vector2.one / 2, Vector2.zero, Vector2.one);
        VisualMenuView.Place(node, box);
        return node.gameObject.AddComponent<HudPreview>();
    }

    /// <summary>Lays the HUD out in the box; it stays empty while the game's HUD does not exist.</summary>
    public void Show(Texture atlas, Sprite orb)
    {
        if (_frame == null) Build();
        GameObject hud = LiveObject.Exists(GameCameras.instance) ? GameCameras.instance.hudCanvas : null;
        tk2dSprite frame = hud == null ? null : hud.GetComponentsInChildren<tk2dSprite>(true).FirstOrDefault(sprite => sprite.name == "HUD_frame");
        Transform orbAt = hud == null ? null : hud.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(sprite => sprite.name == "Orb Full")?.transform;
        Transform[] masks = Enumerable.Range(1, Masks)
            .Select(i => hud == null ? null : hud.GetComponentsInChildren<Transform>(true).FirstOrDefault(part => part.name == "Health " + i)).ToArray();
        tk2dSpriteDefinition full = GameMaskSprites.Full;
        bool ready = frame != null && orbAt != null && orb != null && full != null && masks.All(mask => mask != null);
        _frame.enabled = _orb.enabled = ready;
        foreach (GameSpriteGraphic mask in _masks) mask.enabled = ready;
        if (!ready) return;

        tk2dSpriteDefinition frameSprite = frame.GetCurrentSpriteDef();
        var parts = new List<(Graphic graphic, Vector3 centre, Vector2 size, float scale)>
        {
            (_frame, Centre(frame.transform, frameSprite.untrimmedBoundsData[0]), Size(frame.transform, frameSprite.untrimmedBoundsData[1]), frame.transform.lossyScale.x),
            (_orb, Centre(orbAt, orb.bounds.center), Size(orbAt, orb.bounds.size), orbAt.lossyScale.x),
        };
        for (int i = 0; i < Masks; i++)
            parts.Add((_masks[i], Centre(masks[i], full.untrimmedBoundsData[0]), Size(masks[i], full.untrimmedBoundsData[1]), masks[i].lossyScale.x));

        // The whole HUD fits the box, centred, every part at the same scale.
        Vector2 min = parts.Select(part => (Vector2)part.centre - part.size / 2).Aggregate(Vector2.Min);
        Vector2 max = parts.Select(part => (Vector2)part.centre + part.size / 2).Aggregate(Vector2.Max);
        Rect box = ((RectTransform)transform).rect;
        float unitsPerPixel = Mathf.Max((max.x - min.x) / box.width, (max.y - min.y) / box.height);
        Vector2 middle = (min + max) / 2;
        foreach ((Graphic graphic, Vector3 centre, Vector2 size, float scale) in parts)
        {
            graphic.rectTransform.anchoredPosition = ((Vector2)centre - middle) / unitsPerPixel;
            graphic.rectTransform.sizeDelta = size / unitsPerPixel;
            if (graphic is GameSpriteGraphic sprite) sprite.Atlas = atlas;
        }
        _frame.Show(frameSprite, unitsPerPixel / frame.transform.lossyScale.x);
        for (int i = 0; i < Masks; i++) _masks[i].Show(full, unitsPerPixel / masks[i].lossyScale.x);
        _orb.sprite = orb;
    }

    private void Build()
    {
        _orb = UiFactory.Image(transform, "Orb", null, Color.white, Vector2.zero, Vector2.one);
        _frame = Sprite("Frame");
        for (int i = 0; i < Masks; i++) _masks.Add(Sprite("Mask" + (i + 1)));
        foreach (Graphic graphic in GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
    }

    private GameSpriteGraphic Sprite(string name)
    {
        RectTransform node = UiFactory.Node(transform, name, Vector2.one / 2, Vector2.zero, Vector2.one);
        return node.gameObject.AddComponent<GameSpriteGraphic>();
    }

    private static Vector3 Centre(Transform part, Vector3 local) => part.position + Vector3.Scale(local, part.lossyScale);

    private static Vector2 Size(Transform part, Vector3 local) => Vector3.Scale(local, part.lossyScale);
}
