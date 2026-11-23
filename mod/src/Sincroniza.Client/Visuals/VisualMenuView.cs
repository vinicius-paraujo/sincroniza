using System;
using System.Collections.Generic;
using System.Linq;
using Modding.Menu;
using Modding.Menu.Config;
using Sincroniza.Client.Localization;
using Sincroniza.Client.Ui;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Visuals;

internal sealed class VisualMenuView
{
    private readonly Localizer _texts;
    private readonly VisualSheets _sheets;
    private readonly List<MenuButton> _rows = new List<MenuButton>();
    private readonly List<GameObject> _highlights = new List<GameObject>();
    // The variant each row shows now, and every variant the row stands for (one, unless it is a family).
    private readonly List<byte> _ids = new List<byte>();
    private readonly List<IReadOnlyList<byte>> _entries = new List<IReadOnlyList<byte>>();
    // Every slot of the list in order: the skins, the community heading and, without the pack, its message.
    private readonly List<RectTransform> _slots = new List<RectTransform>();
    private readonly Dictionary<byte, int> _slotOf = new Dictionary<byte, int>();
    private readonly Text _title, _name, _variant, _description, _confirmLabel, _sourceLabel, _backLabel, _heading, _empty;
    private readonly MenuButton _confirm, _source, _back;
    private readonly RectTransform _thumb;
    private readonly VisualPreview _preview;
    private readonly Image _flash;
    private float _scroll;
    public MenuScreen Screen { get; }
    public VisualDialog Dialog { get; }
    public IReadOnlyList<MenuButton> Rows => _rows;

    public VisualMenuView(VisualSheets sheets, Localizer texts, Action<byte> browse, Action<byte> confirm, Action<byte> source, Action back)
    {
        _texts = texts; _sheets = sheets;
        // The convenience builder applies vanilla menu scaling and anchors; this screen owns one reference frame.
        var builder = new MenuBuilder("SincronizaVisualsScreen");
        Screen = builder.Screen;
        Fit(Screen);
        Screen.title = Group(Screen.transform, "Header");
        Screen.content = Group(Screen.transform, "Content");
        Screen.controls = Group(Screen.transform, "Controls");
        _title = Text(Screen.title.transform, "Title", 50, VisualMenuLayout.Title);

        Transform root = Screen.content.transform;
        Image glow = UiFactory.Image(root, "PreviewGlow", DrawnSprites.Glow, new Color(0.93f, 0.9f, 0.93f, 0.16f), Vector2.zero, Vector2.one);
        Place(glow.rectTransform, VisualMenuLayout.Preview);
        _preview = UiFactory.Node(root, "Preview", Vector2.one / 2, Vector2.zero, Vector2.one).gameObject.AddComponent<VisualPreview>();
        Place(_preview.rectTransform, VisualMenuLayout.Preview);
        _preview.raycastTarget = false;
        _name = Text(root, "Name", 46, VisualMenuLayout.Name);
        _variant = Text(root, "Variant", 30, VisualMenuLayout.Variant, GameFonts.Body);
        _variant.color = Palette.Amber;
        _description = Text(root, "Description", 27, VisualMenuLayout.Description, GameFonts.Body);
        _description.horizontalOverflow = HorizontalWrapMode.Wrap;
        _description.supportRichText = true;

        // Rows outside the list are clipped, so the list can hold the whole skin pack and scroll.
        RectTransform viewport = UiFactory.Node(root, "List", Vector2.one / 2, Vector2.zero, Vector2.one);
        Place(viewport, VisualMenuLayout.List);
        viewport.gameObject.AddComponent<RectMask2D>();
        RectTransform list = UiFactory.Node(viewport, "Slots", Vector2.one / 2, new Vector2(960 - VisualMenuLayout.List.CenterX, VisualMenuLayout.List.CenterY - 540), new Vector2(1920, 1080));

        foreach (byte visual in sheets.Available.Where(VisualCatalog.IsBundled)) AddRow(list, new[] { visual }, browse, confirm, back);
        _heading = Text(list, "CommunityHeading", 20, VisualMenuLayout.List);
        _heading.alignment = TextAnchor.LowerLeft;
        _heading.color = new Color(0.66f, 0.64f, 0.6f, 1);
        _slots.Add(_heading.rectTransform);
        IEnumerable<KeyValuePair<byte, SkinManifest>> pack = sheets.Available.Where(sheets.IsCommunity)
            .Select(id => new KeyValuePair<byte, SkinManifest>(id, sheets.Manifest(id)));
        foreach (IReadOnlyList<byte> entry in SkinFamilies.Group(pack)) AddRow(list, entry, browse, confirm, back);
        if (!sheets.Available.Any(sheets.IsCommunity))
        {
            _empty = Text(list, "PackMissing", 24, VisualMenuLayout.List, GameFonts.Body);
            _empty.fontStyle = FontStyle.Italic;
            _empty.alignment = TextAnchor.UpperLeft;
            _empty.horizontalOverflow = HorizontalWrapMode.Wrap;
            _empty.color = new Color(0.66f, 0.64f, 0.6f, 1);
            _slots.Add(_empty.rectTransform);
        }
        if (VisualMenuLayout.MaxScroll(_slots.Count) > 0)
        {
            Image track = UiFactory.Image(root, "ScrollTrack", null, new Color(1, 1, 1, 0.12f), Vector2.zero, Vector2.one);
            Place(track.rectTransform, VisualMenuLayout.ScrollTrack);
            _thumb = UiFactory.Image(track.transform, "Thumb", null, Palette.Amber, Vector2.zero, Vector2.one).rectTransform;
        }

        _confirm = Button(Screen.controls.transform, "Confirm", VisualMenuLayout.Confirm, () => confirm(Browsed), back, 27);
        _source = Button(Screen.controls.transform, "Source", VisualMenuLayout.Source, () => source(Browsed), back, 27);
        _back = Button(Screen.controls.transform, "Back", VisualMenuLayout.Back, back, back, 27);
        _confirmLabel = _confirm.GetComponentInChildren<Text>();
        _sourceLabel = _source.GetComponentInChildren<Text>();
        _backLabel = _back.GetComponentInChildren<Text>();
        VisualButtonHint.Attach(_confirm, false);
        VisualButtonHint.AttachKey(_source, "F");
        VisualButtonHint.Attach(_back, true);
        Screen.defaultHighlight = _rows[0];
        Dialog = new VisualDialog(Screen.transform, Screen.content, Screen.controls);
        _flash = UiFactory.Image(Screen.transform, "Applied", null, new Color(1, 1, 1, 0), Vector2.zero, new Vector2(1920, 1080));
        _flash.gameObject.AddComponent<VisualFlash>();
        builder.Build();
        Layout();
    }

    public byte Browsed { get; private set; }
    public bool BrowsingCommunity => _sheets.IsCommunity(Browsed);

    public void Refresh(byte applied)
    {
        _title.text = _texts.Get("visuals.title");
        _confirmLabel.text = _texts.Get("visuals.confirm");
        _sourceLabel.text = _texts.Get("visuals.source");
        _backLabel.text = _texts.Get("visuals.back");
        _heading.text = _texts.Get("visuals.community.section");
        if (_empty != null) _empty.text = _texts.Get("visuals.community.empty");
        for (int i = 0; i < _rows.Count; i++)
        {
            _rows[i].GetComponentInChildren<Text>().text = Name(_ids[i]) + (SkinFamilies.IndexOf(_entries[i], applied) >= 0
                ? "  <size=21><i><color=#EBB23C>" + _texts.Get("visuals.inUse") + "</color></i></size>" : string.Empty);
        }
    }

    public void Browse(byte visual)
    {
        Browsed = visual;
        int row = RowIndex(visual);
        if (row >= 0) _ids[row] = visual;
        for (int i = 0; i < _rows.Count; i++) _highlights[i].SetActive(i == row);
        _name.text = Name(visual);
        SkinManifest manifest = _sheets.Manifest(visual);
        IReadOnlyList<byte> entry = row >= 0 ? _entries[row] : new[] { visual };
        bool family = entry.Count > 1;
        _variant.gameObject.SetActive(family);
        if (family) _variant.text = _texts.Get("visuals.variant", manifest.VariantIn(GameLanguage.Current()), SkinFamilies.IndexOf(entry, visual) + 1, entry.Count);
        Place(_description.rectTransform, family ? VisualMenuLayout.DescriptionWithVariant : VisualMenuLayout.Description);
        _description.fontStyle = manifest == null ? FontStyle.Italic : FontStyle.Normal;
        _description.text = manifest == null
            ? _texts.Get("visuals." + VisualCatalog.Key(visual) + ".description")
            : _texts.Get(manifest.Via == null ? "visuals.community.credit" : "visuals.community.creditVia",
                "<color=#EBB23C>" + manifest.Author + "</color>", manifest.Via);
        _preview.Show(_sheets, visual);
        if (_slotOf.TryGetValue(visual, out int slot)) _scroll = VisualMenuLayout.ScrollTo(slot, _slots.Count, _scroll);
        Layout();
    }

    public void Highlight(byte visual) => Screen.defaultHighlight = RowOf(visual);

    public MenuButton RowOf(byte visual) => _rows[Math.Max(0, RowIndex(visual))];

    /// <summary>Shows the next or previous variant of the browsed family; false when it has only one.</summary>
    public bool Cycle(int direction)
    {
        int row = RowIndex(Browsed);
        if (row < 0 || _entries[row].Count < 2) return false;
        Browse(SkinFamilies.Step(_entries[row], Browsed, direction));
        return true;
    }

    private int RowIndex(byte visual)
    {
        for (int i = 0; i < _entries.Count; i++) if (SkinFamilies.IndexOf(_entries[i], visual) >= 0) return i;
        return -1;
    }
    public void Flash() => _flash.color = new Color(1, 1, 1, 0.6f);

    private string Name(byte id) => _sheets.Manifest(id)?.FamilyNameIn(GameLanguage.Current())
        ?? _texts.Get("visuals." + VisualCatalog.Key(id) + ".name");

    private void AddRow(Transform list, IReadOnlyList<byte> entry, Action<byte> browse, Action<byte> confirm, Action back)
    {
        MenuBox box = VisualMenuLayout.List;
        int index = _rows.Count;
        MenuButton row = Button(list, "Visual" + entry[0], new MenuBox(box.X, box.Y, box.Width, 80), () => confirm(_ids[index]), back, 35);
        Text label = row.GetComponentInChildren<Text>();
        label.alignment = TextAnchor.MiddleLeft;
        label.resizeTextForBestFit = true; label.resizeTextMinSize = 26; label.resizeTextMaxSize = 35;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.rectTransform.sizeDelta = new Vector2(box.Width - 74, 48);
        label.rectTransform.anchoredPosition = new Vector2(13, 0);
        GameObject highlight = Selection(row.transform, box.Width, 80);
        highlight.transform.SetAsFirstSibling();
        row.OnSelected += _ => browse(_ids[index]);
        foreach (byte visual in entry) _slotOf[visual] = _slots.Count;
        _slots.Add((RectTransform)row.transform);
        _rows.Add(row); _highlights.Add(highlight); _ids.Add(entry[0]); _entries.Add(entry);
    }

    /// <summary>Places the list for the current scroll and the actions for the browsed skin.</summary>
    private void Layout()
    {
        for (int i = 0; i < _slots.Count; i++) Place(_slots[i], VisualMenuLayout.Row(i, _slots.Count, _scroll));
        if (_heading != null)
        {
            MenuBox heading = VisualMenuLayout.Row(_slots.IndexOf(_heading.rectTransform), _slots.Count, _scroll);
            Place(_heading.rectTransform, new MenuBox(heading.X + 36, heading.Y, heading.Width - 36, heading.Height - 14));
        }
        if (_empty != null)
        {
            MenuBox empty = VisualMenuLayout.Row(_slots.IndexOf(_empty.rectTransform), _slots.Count, _scroll);
            Place(_empty.rectTransform, new MenuBox(empty.X + 36, empty.Y, empty.Width - 50, empty.Height * 2));
        }
        if (_thumb != null)
        {
            float track = VisualMenuLayout.ScrollTrack.Height, max = VisualMenuLayout.MaxScroll(_slots.Count);
            float size = track * VisualMenuLayout.List.Height / (VisualMenuLayout.List.Height + max);
            _thumb.sizeDelta = new Vector2(VisualMenuLayout.ScrollTrack.Width, size);
            _thumb.anchoredPosition = new Vector2(0, track / 2 - size / 2 - (track - size) * _scroll / max);
        }
        bool source = BrowsingCommunity;
        _source.gameObject.SetActive(source);
        Place((RectTransform)_confirm.transform, source ? VisualMenuLayout.ConfirmWithSource : VisualMenuLayout.Confirm);
        Place((RectTransform)_back.transform, source ? VisualMenuLayout.BackWithSource : VisualMenuLayout.Back);
        SetNavigation(source);
    }

    private void SetNavigation(bool source)
    {
        MenuButton current = RowOf(Browsed);
        for (int i = 0; i < _rows.Count; i++) _rows[i].navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit,
            selectOnUp = _rows[(i + _rows.Count - 1) % _rows.Count],
            selectOnDown = _rows[(i + 1) % _rows.Count],
            // Left and right choose the variant on a family, so they cannot also leave the row.
            selectOnRight = _entries[i].Count > 1 ? null : _confirm,
        };
        MenuButton afterConfirm = source ? _source : _back;
        _confirm.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = current, selectOnRight = afterConfirm, selectOnUp = current };
        _source.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = _confirm, selectOnRight = _back, selectOnUp = current };
        _back.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = afterConfirm, selectOnRight = current, selectOnUp = current };
    }

    internal static void Fit(MenuScreen screen)
    {
        var rect = (RectTransform)screen.transform;
        var canvas = (RectTransform)rect.parent;
        float scale = VisualMenuLayout.Scale(canvas.rect.width, canvas.rect.height);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one / 2;
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(1920, 1080);
        rect.localScale = new Vector3(scale, scale, 1);
    }

    internal static void Place(RectTransform rect, MenuBox box)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one / 2;
        rect.localScale = Vector3.one;
        rect.sizeDelta = new Vector2(box.Width, box.Height);
        rect.anchoredPosition = new Vector2(box.CenterX - 960, 540 - box.CenterY);
    }

    internal static CanvasGroup Group(Transform parent, string name)
    {
        RectTransform node = UiFactory.Node(parent, name, Vector2.one / 2, Vector2.zero, new Vector2(1920, 1080));
        return node.gameObject.AddComponent<CanvasGroup>();
    }

    internal static Text Text(Transform parent, string name, int size, MenuBox box, Font font = null)
    {
        Text text = UiFactory.Text(parent, name, font ?? GameFonts.Title, size, Palette.LilacWhite, Vector2.zero, Vector2.one);
        Place(text.rectTransform, box);
        text.verticalOverflow = VerticalWrapMode.Truncate;
        return text;
    }

    internal static MenuButton Button(Transform parent, string name, MenuBox box, Action submit, Action cancel, int fontSize)
    {
        new ContentArea(parent.gameObject, new NullContentLayout()).AddMenuButton(name, new MenuButtonConfig
        {
            SubmitAction = _ => submit(),
            CancelAction = _ => cancel(),
            Style = new MenuButtonStyle { TextSize = fontSize, Height = new RelLength(box.Height) },
        }, out MenuButton button);
        Place((RectTransform)button.transform, box);
        Text label = button.GetComponentInChildren<Text>();
        label.GetComponent<ContentSizeFitter>().enabled = false;
        label.GetComponent<FixVerticalAlign>().enabled = false;
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = Vector2.one / 2;
        label.rectTransform.sizeDelta = new Vector2(box.Width, box.Height);
        label.rectTransform.anchoredPosition = Vector2.zero;
        label.color = Palette.LilacWhite;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        // Native cursor clips can re-enable their images; custom rows and hints supply their own focus feedback.
        foreach (Animator animator in button.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
        foreach (Image image in button.GetComponentsInChildren<Image>(true)) image.enabled = false;
        Image hitArea = button.gameObject.AddComponent<Image>();
        hitArea.color = Color.clear;
        button.targetGraphic = hitArea;
        button.transition = Selectable.Transition.None;
        return button;
    }

    private static GameObject Selection(Transform parent, float width, float height)
    {
        RectTransform root = UiFactory.Node(parent, "Selection", Vector2.one / 2, Vector2.zero, new Vector2(width, height));
        Image fill = UiFactory.Image(root, "Fill", DrawnSprites.FadeIn, new Color(0.17f, 0.13f, 0.09f, 0.85f), Vector2.zero, new Vector2(width, height));
        fill.transform.localRotation = Quaternion.Euler(0, 0, 180);
        UiFactory.Image(root, "Edge", null, Palette.Amber, new Vector2(-width / 2 + 1.44f, 0), new Vector2(2.88f, height));
        Image diamond = UiFactory.Image(root, "Diamond", null, Palette.Amber, new Vector2(-width / 2 + 24, 0), new Vector2(13.44f, 13.44f));
        diamond.transform.localRotation = Quaternion.Euler(0, 0, 45);
        root.gameObject.SetActive(false);
        return root.gameObject;
    }
}
