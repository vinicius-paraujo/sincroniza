using System;
using System.Collections.Generic;
using System.Linq;
using Sincroniza.Client.Ui;
using Sincroniza.Core.Barrier;
using UnityEngine;

namespace Sincroniza.Client.Spectating.Presentation;

/// <summary>
/// One mask per player still alive, each from that player's own HUD. The watched player's mask is lit and a
/// little larger; the others are darkened.
/// </summary>
public sealed class LivingMasks
{
    private const float Spacing = 62f;
    private const float WatchedHeight = 66f;
    private const float OtherHeight = 58f;

    private static readonly Color Dimmed = new Color(0.42f, 0.42f, 0.42f, 1f);

    private readonly RectTransform _row;
    private readonly Func<MaskOwner, Texture> _atlasOf;
    private readonly List<GameSpriteGraphic> _masks = new List<GameSpriteGraphic>();
    private readonly List<ushort> _players = new List<ushort>();
    private ushort? _watched;

    public LivingMasks(Transform parent, Vector2 position, Func<MaskOwner, Texture> atlasOf)
    {
        _row = UiFactory.Node(parent, "Living", new Vector2(0.5f, 0.5f), position, new Vector2(400, WatchedHeight));
        _atlasOf = atlasOf;
    }

    /// <summary>
    /// Called every frame: a player's HUD may finish loading while the band is on screen, and players die or
    /// leave at any moment. The masks are only rebuilt when something changed.
    /// </summary>
    public void Show(IReadOnlyList<ushort> players, ushort? watched)
    {
        tk2dSpriteDefinition full = GameMaskSprites.Full;
        if (full == null) return;

        bool changed = watched != _watched || !players.SequenceEqual(_players);
        if (changed)
        {
            _players.Clear();
            _players.AddRange(players);
            _watched = watched;
            while (_masks.Count < players.Count) _masks.Add(CreateMask());
        }

        for (int i = 0; i < _masks.Count; i++)
        {
            bool used = i < players.Count;
            if (changed) _masks[i].gameObject.SetActive(used);
            if (!used) continue;

            Texture atlas = _atlasOf?.Invoke(MaskOwner.Remote(players[i]));
            if (changed || _masks[i].Atlas != atlas) Draw(i, full, atlas);
        }
    }

    private void Draw(int index, tk2dSpriteDefinition full, Texture atlas)
    {
        GameSpriteGraphic mask = _masks[index];
        bool lit = _players[index] == _watched;
        mask.rectTransform.anchoredPosition = new Vector2((index - (_players.Count - 1) / 2f) * Spacing, 0);
        mask.color = lit ? Color.white : Dimmed;
        mask.Atlas = atlas;
        mask.Show(full, full.boundsData[1].y / (lit ? WatchedHeight : OtherHeight));
    }

    private GameSpriteGraphic CreateMask()
    {
        GameSpriteGraphic mask = new GameObject("Mask", typeof(RectTransform)).AddComponent<GameSpriteGraphic>();
        mask.rectTransform.SetParent(_row, false);
        mask.raycastTarget = false;
        SoftOutline.Add(mask);
        return mask;
    }
}
