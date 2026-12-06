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
    private DialogUnroll _unroll;
    private bool _open;

    public VisualDialog(Transform screen, params CanvasGroup[] behind)
    {
        _behind = behind;
        CanvasGroup group = VisualMenuView.Group(screen, "Dialog");
        _root = group.gameObject;
        Transform root = _root.transform;
        Image veil = UiFactory.Image(root, "Veil", null, new Color(0, 0, 0, 0.72f), Vector2.zero, new Vector2(1920, 1080));
        // The message opens like a scroll: a mask grows from the middle while the two rules travel to its edges.
        RectTransform mask = UiFactory.Node(root, "Scroll", Vector2.one / 2, Vector2.zero, Vector2.one);
        VisualMenuView.Place(mask, VisualMenuLayout.Dialog);
        mask.gameObject.AddComponent<RectMask2D>();
        MenuBox box = VisualMenuLayout.Dialog;
        Transform content = UiFactory.Node(mask, "Content", Vector2.one / 2, new Vector2(960 - box.CenterX, box.CenterY - 540), new Vector2(1920, 1080));
        Image panel = UiFactory.Image(content, "Panel", null, new Color(0.035f, 0.04f, 0.05f, 0.97f), Vector2.zero, Vector2.one);
        VisualMenuView.Place(panel.rectTransform, VisualMenuLayout.Dialog);
        RectTransform top = Rule(root, box.Y);
        RectTransform bottom = Rule(root, box.Bottom);
        _title = VisualMenuView.Text(content, "Title", 40, VisualMenuLayout.DialogTitle);
        _body = VisualMenuView.Text(content, "Body", 30, VisualMenuLayout.DialogBody, GameFonts.Body);
        _body.horizontalOverflow = HorizontalWrapMode.Wrap;
        _body.verticalOverflow = VerticalWrapMode.Overflow;
        _body.lineSpacing = 1.1f;
        _link = VisualMenuView.Text(content, "Link", 28, VisualMenuLayout.DialogLink, GameFonts.Body);
        _link.color = Palette.Amber;
        _primary = VisualMenuView.Button(content, "Primary", VisualMenuLayout.DialogPrimary, () => Answer(_onPrimary), Close, 28);
        _secondary = VisualMenuView.Button(content, "Secondary", VisualMenuLayout.DialogSecondary, () => Answer(_onSecondary), Close, 28);
        _primaryLabel = _primary.GetComponentInChildren<Text>();
        _secondaryLabel = _secondary.GetComponentInChildren<Text>();
        VisualFocus.Attach(_primary);
        VisualFocus.Attach(_secondary);
        _primary.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = _secondary, selectOnLeft = _secondary };
        _secondary.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = _primary, selectOnLeft = _primary };
        _unroll = _root.AddComponent<DialogUnroll>();
        _unroll.Setup(group, veil, mask, top, bottom);
        _root.SetActive(false);
    }

    public bool IsOpen => _open;
    public MenuButton Primary => _primary;

    /// <summary>Closes the message without an answer, as cancelling does.</summary>
    public void Dismiss() => Close();

    /// <param name="onClose">Runs after any answer and after cancelling, to give the selection back.</param>
    public void Show(string title, string body, string link, string primary, Action onPrimary, string secondary, Action onSecondary, Action onClose)
    {
        _title.text = title; _body.text = body; _link.text = link ?? string.Empty;
        _primaryLabel.text = primary; _secondaryLabel.text = secondary;
        _onPrimary = onPrimary; _onSecondary = onSecondary; _onClose = onClose;
        foreach (CanvasGroup group in _behind) group.interactable = false;
        _open = true;
        _root.SetActive(true);
        _root.transform.SetAsLastSibling();
        _unroll.Open();
        EventSystem.current?.SetSelectedGameObject(_primary.gameObject);
    }

    /// <summary>The answer runs before the close callback, so that callback already knows what was chosen.</summary>
    private void Answer(Action action)
    {
        if (!IsOpen) return;
        action?.Invoke();
        Close();
    }

    private void Close()
    {
        if (!IsOpen) return;
        _open = false;
        _unroll.Close();
        foreach (CanvasGroup group in _behind) group.interactable = true;
        _onClose?.Invoke();
    }

    private static RectTransform Rule(Transform root, float y)
    {
        Image rule = UiFactory.Image(root, "Rule", null, new Color(0.42f, 0.35f, 0.21f, 1), Vector2.zero, Vector2.one);
        VisualMenuView.Place(rule.rectTransform, new MenuBox(VisualMenuLayout.Dialog.X, y - 1, VisualMenuLayout.Dialog.Width, 2));
        return rule.rectTransform;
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

/// <summary>
/// Unrolls the message from its middle towards the top and the bottom, and rolls it back up when it closes. It runs on
/// unscaled time, because the pause menu stops the game's clock.
/// </summary>
internal sealed class DialogUnroll : MonoBehaviour
{
    private const float Seconds = 0.28f, VeilAlpha = 0.72f;
    private CanvasGroup _group;
    private Image _veil;
    private RectTransform _mask, _top, _bottom;
    private float _progress;
    private bool _opening;

    public void Setup(CanvasGroup group, Image veil, RectTransform mask, RectTransform top, RectTransform bottom)
    {
        _group = group; _veil = veil; _mask = mask; _top = top; _bottom = bottom;
        Apply();
    }

    public void Open()
    {
        _opening = true;
        _group.interactable = true;
        Apply();
    }

    /// <summary>The buttons stop answering at once; the message disappears when it has rolled up.</summary>
    public void Close()
    {
        _opening = false;
        _group.interactable = false;
    }

    private void Update()
    {
        _progress = Mathf.MoveTowards(_progress, _opening ? 1 : 0, Time.unscaledDeltaTime / Seconds);
        Apply();
        if (!_opening && _progress <= 0) gameObject.SetActive(false);
    }

    private void Apply()
    {
        // Opening is fast at first and gentle at the end; closing plays the same curve backwards.
        float eased = 1 - Mathf.Pow(1 - _progress, 3);
        MenuBox box = VisualMenuLayout.Dialog;
        float height = Mathf.Max(2, box.Height * eased);
        _mask.sizeDelta = new Vector2(box.Width, height);
        _top.anchoredPosition = new Vector2(_top.anchoredPosition.x, 540 - box.CenterY + height / 2);
        _bottom.anchoredPosition = new Vector2(_bottom.anchoredPosition.x, 540 - box.CenterY - height / 2);
        Color veil = _veil.color;
        veil.a = VeilAlpha * _progress;
        _veil.color = veil;
    }
}
