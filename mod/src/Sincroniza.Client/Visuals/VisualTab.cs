using System;
using Sincroniza.Client.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sincroniza.Client.Visuals;

/// <summary>What the skins menu lists: the knight skins everyone sees, or this player's own HUD.</summary>
internal enum MenuTab
{
    Knight,
    Hud,
}

/// <summary>
/// One tab under the menu's title, coloured when it is the one shown. It is not part of the menu's navigation: the
/// mouse clicks it, and left or right on the list switches tabs from the keyboard or a controller. An arrow on its outer side marks
/// that the tabs switch sideways.
/// </summary>
internal sealed class VisualTab : MonoBehaviour, IPointerClickHandler
{
    private static readonly Color Idle = new Color(0.7f, 0.64f, 0.54f, 1);

    private Action _clicked;
    private bool _right;
    private Text _label;
    private RectTransform _arrow;

    public static VisualTab Create(Transform parent, string name, MenuBox box, bool right, Action clicked)
    {
        Text label = VisualMenuView.Text(parent, name, 34, box);
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.raycastTarget = true;
        VisualTab tab = label.gameObject.AddComponent<VisualTab>();
        tab._label = label;
        tab._right = right;
        tab._clicked = clicked;
        tab._arrow = VisualMenuView.Cursor(label.transform, "Arrow", right ? 1 : -1);
        return tab;
    }

    public string Text
    {
        set
        {
            _label.text = value;
            float offset = _label.preferredWidth / 2 + 30;
            _arrow.anchoredPosition = new Vector2(_right ? offset : -offset, 0);
        }
    }

    public void SetActive(bool active)
    {
        _label.color = active ? Palette.Amber : Idle;
        _arrow.GetComponent<Image>().color = Idle;
    }

    public void OnPointerClick(PointerEventData data)
    {
        if (data.button == PointerEventData.InputButton.Left) _clicked();
    }
}
