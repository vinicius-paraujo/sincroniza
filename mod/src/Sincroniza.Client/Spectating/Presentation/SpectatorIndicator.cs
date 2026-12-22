using System;
using System.Collections.Generic;
using Sincroniza.Client.Ui;
using Sincroniza.Core.Barrier;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Spectating.Presentation;

/// <summary>
/// The fixed text at the bottom centre: "Spectating", the watched player's name between the switch arrows, and
/// a mask per living player. It has no panel, so the fight stays visible behind it.
/// </summary>
public sealed class SpectatorIndicator : MonoBehaviour
{
    private const float CentreHeight = 165f;
    private const float ArrowWidth = 34f;
    private const float ArrowGap = 34f;
    private const float NameHeight = 17f;
    private const float PulseSeconds = 0.3f;

    private CanvasGroup _group;
    private Text _label;
    private Text _name;
    private LivingMasks _masks;
    private Image _left;
    private Image _right;
    private RectTransform _pulsing;
    private float _pulse;
    private float _targetAlpha;

    public static SpectatorIndicator Create(Func<MaskOwner, Texture> atlasOf)
    {
        Canvas canvas = UiFactory.Canvas("Sincroniza Spectator Indicator", sortingOrder: 52);
        SpectatorIndicator indicator = canvas.gameObject.AddComponent<SpectatorIndicator>();
        indicator.Build(canvas.transform, atlasOf);
        return indicator;
    }

    public void Show(string label, string name)
    {
        _label.text = label;
        MenuPointer.Load(_left);
        MenuPointer.Load(_right);
        SetName(name);
        _targetAlpha = 1f;
    }

    public void Switch(string name, int direction)
    {
        SetName(name);
        _pulsing = (direction < 0 ? _left : _right).rectTransform;
        _pulse = PulseSeconds;
    }

    /// <summary>The players that can be watched. With a single one there is nobody to switch to, so the arrows go.</summary>
    public void ShowPlayers(IReadOnlyList<ushort> living, ushort? watched)
    {
        _masks.Show(living, watched);
        bool canSwitch = living.Count > 1;
        _left.gameObject.SetActive(canSwitch);
        _right.gameObject.SetActive(canSwitch);
    }

    public void Hide() => _targetAlpha = 0f;

    public bool Hidden => _group.alpha <= 0f;

    private void Build(Transform root, Func<MaskOwner, Texture> atlasOf)
    {
        _group = root.GetComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;

        RectTransform panel = UiFactory.Node(root, "Panel", new Vector2(0.5f, 0f), new Vector2(0, CentreHeight), new Vector2(900, 200));
        _label = UiFactory.Text(panel, "Label", GameFonts.Body, 32, Palette.LilacWhite, new Vector2(0, 59), new Vector2(600, 40));
        _label.fontStyle = FontStyle.Italic;
        SoftOutline.Add(_label);
        _name = UiFactory.Text(panel, "Name", GameFonts.Title, 44, Palette.LilacWhite, new Vector2(0, NameHeight), new Vector2(900, 56));
        SoftOutline.Add(_name);

        _left = Arrow(panel, "Left", -1);
        _right = Arrow(panel, "Right", 1);
        _masks = new LivingMasks(panel, new Vector2(0, -58), atlasOf);
    }

    private static Image Arrow(Transform parent, string name, int direction)
    {
        Image arrow = MenuPointer.Create(parent, name, direction, ArrowWidth, new Vector2(0, NameHeight));
        SoftOutline.Add(arrow);
        return arrow;
    }

    private void SetName(string name)
    {
        _name.text = name.ToUpperInvariant();
        float offset = _name.preferredWidth / 2f + ArrowGap + ArrowWidth / 2f;
        _left.rectTransform.anchoredPosition = new Vector2(-offset, NameHeight);
        _right.rectTransform.anchoredPosition = new Vector2(offset, NameHeight);
    }

    private void Update()
    {
        _group.alpha = Mathf.MoveTowards(_group.alpha, _targetAlpha, 2.5f * Time.unscaledDeltaTime);
        if (_pulsing == null) return;

        _pulse -= Time.unscaledDeltaTime;
        float scale = 1f + 0.25f * Mathf.Clamp01(_pulse / PulseSeconds);
        _pulsing.localScale = new Vector3(Mathf.Sign(_pulsing.localScale.x) * scale, scale, 1);
        if (_pulse <= 0f) _pulsing = null;
    }
}
