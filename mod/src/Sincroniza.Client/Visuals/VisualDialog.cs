using System;
using Sincroniza.Client.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// A message over the skins menu with two answers. While it is open, the list and the menu actions cannot be
/// selected, so the keyboard and the controller only move between its two buttons.
/// </summary>
internal sealed class VisualDialog
{
    private readonly GameObject _root;
    private readonly CanvasGroup[] _behind;
    private readonly Text _title, _body, _link, _primaryLabel, _secondaryLabel;
    private readonly MenuButton _primary, _secondary;
    private Action _onPrimary, _onSecondary, _onClose;

    public VisualDialog(Transform screen, params CanvasGroup[] behind)
    {
        _behind = behind;
        _root = VisualMenuView.Group(screen, "Dialog").gameObject;
        Transform root = _root.transform;
        UiFactory.Image(root, "Veil", null, new Color(0, 0, 0, 0.72f), Vector2.zero, new Vector2(1920, 1080));
        Image panel = UiFactory.Image(root, "Panel", null, new Color(0.035f, 0.04f, 0.05f, 0.97f), Vector2.zero, Vector2.one);
        VisualMenuView.Place(panel.rectTransform, VisualMenuLayout.Dialog);
        Rule(root, VisualMenuLayout.Dialog.Y);
        Rule(root, VisualMenuLayout.Dialog.Bottom);
        _title = VisualMenuView.Text(root, "Title", 40, VisualMenuLayout.DialogTitle);
        _body = VisualMenuView.Text(root, "Body", 30, VisualMenuLayout.DialogBody, GameFonts.Body);
        _body.horizontalOverflow = HorizontalWrapMode.Wrap;
        _body.verticalOverflow = VerticalWrapMode.Overflow;
        _body.lineSpacing = 1.1f;
        _link = VisualMenuView.Text(root, "Link", 28, VisualMenuLayout.DialogLink, GameFonts.Body);
        _link.color = Palette.Amber;
        _primary = VisualMenuView.Button(root, "Primary", VisualMenuLayout.DialogPrimary, () => Answer(_onPrimary), Close, 28);
        _secondary = VisualMenuView.Button(root, "Secondary", VisualMenuLayout.DialogSecondary, () => Answer(_onSecondary), Close, 28);
        _primaryLabel = _primary.GetComponentInChildren<Text>();
        _secondaryLabel = _secondary.GetComponentInChildren<Text>();
        VisualFocus.Attach(_primary);
        VisualFocus.Attach(_secondary);
        _primary.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = _secondary, selectOnLeft = _secondary };
        _secondary.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = _primary, selectOnLeft = _primary };
        _root.SetActive(false);
    }

    public bool IsOpen => _root.activeSelf;
    public MenuButton Primary => _primary;

    /// <param name="onClose">Runs after any answer and after cancelling, to give the selection back.</param>
    public void Show(string title, string body, string link, string primary, Action onPrimary, string secondary, Action onSecondary, Action onClose)
    {
        _title.text = title; _body.text = body; _link.text = link ?? string.Empty;
        _primaryLabel.text = primary; _secondaryLabel.text = secondary;
        _onPrimary = onPrimary; _onSecondary = onSecondary; _onClose = onClose;
        foreach (CanvasGroup group in _behind) group.interactable = false;
        _root.SetActive(true);
        _root.transform.SetAsLastSibling();
        EventSystem.current?.SetSelectedGameObject(_primary.gameObject);
    }

    private void Answer(Action action)
    {
        Close();
        action?.Invoke();
    }

    private void Close()
    {
        if (!IsOpen) return;
        _root.SetActive(false);
        foreach (CanvasGroup group in _behind) group.interactable = true;
        _onClose?.Invoke();
    }

    private static void Rule(Transform root, float y)
    {
        Image rule = UiFactory.Image(root, "Rule", null, new Color(0.42f, 0.35f, 0.21f, 1), Vector2.zero, Vector2.one);
        VisualMenuView.Place(rule.rectTransform, new MenuBox(VisualMenuLayout.Dialog.X, y - 1, VisualMenuLayout.Dialog.Width, 2));
    }
}

/// <summary>Colours a text-only button amber while it is selected, as the menu's other actions do.</summary>
internal sealed class VisualFocus : MonoBehaviour, ISelectHandler, IDeselectHandler
{
    private Text _label;
    public static void Attach(MenuButton button) => button.gameObject.AddComponent<VisualFocus>()._label = button.GetComponentInChildren<Text>();
    public void OnSelect(BaseEventData data) => _label.color = Palette.Amber;
    public void OnDeselect(BaseEventData data) => _label.color = Palette.LilacWhite;
}
