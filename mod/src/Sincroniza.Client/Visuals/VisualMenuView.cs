using System;
using System.Collections.Generic;
using System.Linq;
using Modding.Menu;
using Modding.Menu.Config;
using Sincroniza.Client.Loading;
using Sincroniza.Client.Localization;
using Sincroniza.Client.Ui;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// The visuals screen: a tab for the knight skins and one for the HUD, one row per catalog entry of the tab, the
/// variant of a family on the arrows, the preview and the credit of the browsed entry, and the option to download
/// other players' skins. The rows are rebuilt whenever the site sends a new catalog or the tab changes; the rest of
/// the screen is built once.
/// </summary>
internal sealed class VisualMenuView
{
    private readonly Localizer _texts;
    private readonly VisualSheets _knights, _huds;
    private readonly HudOwner _hud;
    private readonly Action<SkinChoice> _browse, _onConfirm;
    private readonly Action _onBack;
    private readonly List<MenuButton> _rows = new List<MenuButton>();
    private readonly List<GameObject> _highlights = new List<GameObject>();
    // The variant each row shows now; it starts at the first and follows the arrows.
    private readonly List<SkinChoice> _shown = new List<SkinChoice>();
    // Every slot of the list in order: the rows and, when the site did not answer, its note.
    private readonly List<RectTransform> _slots = new List<RectTransform>();
    private readonly RectTransform _list, _track, _thumb;
    private readonly Text _title, _name, _variant, _count, _description, _confirmLabel, _sourceLabel, _backLabel, _autoLabel, _offline;
    private readonly MenuButton _confirm, _source, _back, _auto;
    private readonly Image _lantern, _lanternGlow;
    private readonly RectTransform _variantLeft, _variantRight;
    private bool _autoOn;
    private readonly VisualPreview _preview;
    private readonly HudPreview _hudPreview;
    private readonly VisualTab _knightTab, _hudTab;
    private readonly Image _flash;
    private IReadOnlyList<SkinMenuEntry> _entries = new SkinMenuEntry[0];
    private SkinChoice _applied;
    private Func<SkinChoice, bool> _downloading = _ => false;
    private float _scroll;
    public MenuScreen Screen { get; }
    public VisualDialog Dialog { get; }
    public IReadOnlyList<SkinMenuEntry> Entries => _entries;

    public VisualMenuView(VisualSheets knights, VisualSheets huds, HudOwner hud, Localizer texts, Action<SkinChoice> browse, Action<SkinChoice> confirm,
        Action<SkinChoice> source, Action toggleAuto, Action<MenuTab> showTab, Action back)
    {
        _texts = texts; _knights = knights; _huds = huds; _hud = hud; _browse = browse; _onConfirm = confirm; _onBack = back;
        // The convenience builder applies vanilla menu scaling and anchors; this screen owns one reference frame.
        var builder = new MenuBuilder("SincronizaVisualsScreen");
        Screen = builder.Screen;
        Fit(Screen);
        Screen.title = Group(Screen.transform, "Header");
        Screen.content = Group(Screen.transform, "Content");
        Screen.controls = Group(Screen.transform, "Controls");
        _title = Text(Screen.title.transform, "Title", 72, VisualMenuLayout.Title);
        _title.color = Palette.Amber;
        _knightTab = VisualTab.Create(Screen.title.transform, "KnightTab", VisualMenuLayout.KnightTab, false, () => showTab(MenuTab.Knight));
        _hudTab = VisualTab.Create(Screen.title.transform, "HudTab", VisualMenuLayout.HudTab, true, () => showTab(MenuTab.Hud));

        Transform root = Screen.content.transform;
        _preview = UiFactory.Node(root, "Preview", Vector2.one / 2, Vector2.zero, Vector2.one).gameObject.AddComponent<VisualPreview>();
        Place(_preview.rectTransform, VisualMenuLayout.Preview);
        _preview.raycastTarget = false;
        _hudPreview = HudPreview.Create(root, VisualMenuLayout.Preview);
        _name = Text(root, "Name", 52, VisualMenuLayout.Name);
        _variant = Text(root, "Variant", 34, VisualMenuLayout.Variant, GameFonts.Body);
        _variant.color = Palette.Amber;
        _variantLeft = Cursor(_variant.transform, "Left", -1);
        _variantRight = Cursor(_variant.transform, "Right", 1);
        _count = Text(root, "Count", 22, VisualMenuLayout.Count, GameFonts.Body);
        _count.color = new Color(0.73f, 0.73f, 0.77f, 1);
        _description = Text(root, "Description", 26, VisualMenuLayout.Description, GameFonts.Body);
        _description.horizontalOverflow = HorizontalWrapMode.Wrap;
        _description.supportRichText = true;

        // Rows outside the list are clipped, so the list can hold the whole catalog and scroll.
        RectTransform viewport = UiFactory.Node(root, "List", Vector2.one / 2, Vector2.zero, Vector2.one);
        Place(viewport, VisualMenuLayout.List);
        viewport.gameObject.AddComponent<RectMask2D>();
        _list = UiFactory.Node(viewport, "Slots", Vector2.one / 2, new Vector2(960 - VisualMenuLayout.List.CenterX, VisualMenuLayout.List.CenterY - 540), new Vector2(1920, 1080));
        _offline = Text(_list, "Offline", 24, VisualMenuLayout.List, GameFonts.Body);
        _offline.fontStyle = FontStyle.Italic;
        _offline.alignment = TextAnchor.UpperLeft;
        _offline.horizontalOverflow = HorizontalWrapMode.Wrap;
        _offline.color = new Color(0.66f, 0.64f, 0.6f, 1);
        Image track = UiFactory.Image(root, "ScrollTrack", null, new Color(1, 1, 1, 0.25f), Vector2.zero, Vector2.one);
        Place(track.rectTransform, VisualMenuLayout.ScrollTrack);
        _track = track.rectTransform;
        // The thumb is wider than the track, so it reads as a handle on a thread.
        _thumb = UiFactory.Image(track.transform, "Thumb", null, Palette.Amber, Vector2.zero, Vector2.one).rectTransform;
        // The track is a thread too thin to aim at, so an invisible strip around it takes the mouse.
        Image grip = UiFactory.Image(track.transform, "Grip", null, new Color(0, 0, 0, 0), Vector2.zero, new Vector2(40, VisualMenuLayout.ScrollTrack.Height));
        grip.transform.SetAsFirstSibling();
        grip.raycastTarget = true;
        track.gameObject.AddComponent<ScrollDrag>().Moved = DragTo;

        // The option is a Lumafly lantern beside its label: dim when off, lit when on.
        _auto = Button(root, "AutoDownload", VisualMenuLayout.AutoDownload, toggleAuto, back, 32);
        _autoLabel = _auto.GetComponentInChildren<Text>();
        _autoLabel.alignment = TextAnchor.MiddleCenter;
        _autoLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
        _lanternGlow = UiFactory.Image(_auto.transform, "LanternGlow", DrawnSprites.Glow, new Color(0.96f, 0.78f, 0.42f, 0.5f), Vector2.zero, new Vector2(150, 150));
        _lantern = UiFactory.Image(_auto.transform, "Lantern", null, Color.white, Vector2.zero, new Vector2(58, 64));
        _lantern.preserveAspect = true;
        _lanternGlow.raycastTarget = _lantern.raycastTarget = false;
        VisualFocus.Attach(_auto);

        _confirm = Button(Screen.controls.transform, "Confirm", VisualMenuLayout.Confirm, () => confirm(Browsed), back, 27);
        _source = Button(Screen.controls.transform, "Source", VisualMenuLayout.Source, () => source(Browsed), back, 27);
        _back = Button(Screen.controls.transform, "Back", VisualMenuLayout.Back, back, back, 27);
        _confirmLabel = _confirm.GetComponentInChildren<Text>();
        _sourceLabel = _source.GetComponentInChildren<Text>();
        _backLabel = _back.GetComponentInChildren<Text>();
        VisualButtonHint.Attach(_confirm, false);
        VisualButtonHint.AttachKey(_source, "F");
        VisualButtonHint.Attach(_back, true);
        Dialog = new VisualDialog(Screen.transform, Screen.content, Screen.controls);
        _flash = UiFactory.Image(Screen.transform, "Applied", null, new Color(1, 1, 1, 0), Vector2.zero, new Vector2(1920, 1080));
        _flash.gameObject.AddComponent<VisualFlash>();
        SetEntries(MenuTab.Knight, new[] { new SkinMenuEntry(0, new byte[] { 0 }) }, false);
        builder.Build();
        Layout();
    }

    public SkinChoice Browsed { get; private set; }

    /// <summary>The tab the rows belong to; it changes only with the rows, in <see cref="SetEntries"/>.</summary>
    public MenuTab Tab { get; private set; }

    /// <summary>The images of what the current tab lists.</summary>
    public VisualSheets Sheets => Tab == MenuTab.Hud ? _huds : _knights;

    /// <summary>Whether the browsed skin names a page of its author.</summary>
    public bool BrowsingWithSource => Source(Browsed) != null;

    /// <summary>
    /// Replaces the rows. Each row keeps the variant it showed when its entry is still listed with it, and the
    /// note about the site is shown when it did not answer.
    /// </summary>
    public void SetEntries(MenuTab tab, IReadOnlyList<SkinMenuEntry> entries, bool offline)
    {
        // Another tab lists other entries, so no row keeps its variant and the browsed entry starts over.
        List<SkinChoice> shown = tab != Tab ? new List<SkinChoice>() : _entries.Select((entry, i) => _shown[i]).ToList();
        if (tab != Tab) { Browsed = SkinChoice.Default; _scroll = 0; }
        Tab = tab;
        foreach (MenuButton row in _rows) UnityEngine.Object.Destroy(row.gameObject);
        _rows.Clear(); _highlights.Clear(); _shown.Clear(); _slots.Clear();
        _entries = entries;
        foreach (SkinMenuEntry entry in entries)
        {
            SkinChoice kept = shown.FirstOrDefault(entry.Holds);
            AddRow(entry, entry.Holds(kept) ? kept : entry.First);
        }
        _offline.gameObject.SetActive(offline);
        if (offline) _slots.Add(_offline.rectTransform);
        Screen.defaultHighlight = _rows[0];
        if (SkinMenu.RowOf(_entries, Browsed) < 0) Browsed = SkinChoice.Default;
    }

    /// <summary>Writes every label for the current language and marks the row in use or downloading.</summary>
    public void Refresh(SkinChoice applied, Func<SkinChoice, bool> downloading)
    {
        _applied = applied;
        _downloading = downloading;
        _title.text = _texts.Get("visuals.title");
        _confirmLabel.text = _texts.Get("visuals.confirm");
        _sourceLabel.text = _texts.Get("visuals.source");
        _backLabel.text = _texts.Get("visuals.back");
        _autoLabel.text = _texts.Get("visuals.autoDownload");
        _knightTab.Text = _texts.Get("visuals.tab.knight");
        _hudTab.Text = _texts.Get("visuals.tab.hud");
        _knightTab.SetActive(Tab == MenuTab.Knight);
        _hudTab.SetActive(Tab == MenuTab.Hud);
        PlaceLantern();
        _offline.text = _texts.Get("visuals.offline");
        for (int i = 0; i < _rows.Count; i++)
        {
            string mark = !_entries[i].Holds(applied) ? null : downloading(applied) ? "visuals.downloading" : "visuals.inUse";
            _rows[i].GetComponentInChildren<Text>().text = EntryName(_entries[i])
                + (mark == null ? string.Empty : "  <size=21><i><color=#EBB23C>" + _texts.Get(mark) + "</color></i></size>");
        }
    }

    public void SetAutoDownload(bool on)
    {
        _autoOn = on;
        PlaceLantern();
    }

    /// <summary>Puts the lantern just left of the centred label, lit or dim, with the game's sprite when it is loaded.</summary>
    private void PlaceLantern()
    {
        if (!_lantern.sprite) _lantern.sprite = GameSprite.Find(LanternSprite);
        _lantern.enabled = _lantern.sprite;
        _lantern.color = _autoOn ? Color.white : new Color(0.42f, 0.42f, 0.45f, 0.9f);
        _lanternGlow.enabled = _autoOn && _lantern.enabled;
        float x = -_autoLabel.preferredWidth / 2 - 56;
        _lantern.rectTransform.anchoredPosition = _lanternGlow.rectTransform.anchoredPosition = new Vector2(x, 0);
    }

    public void Browse(SkinChoice visual)
    {
        int row = SkinMenu.RowOf(_entries, visual);
        if (row < 0) { row = 0; visual = SkinChoice.Default; }
        Browsed = visual;
        _shown[row] = visual;
        for (int i = 0; i < _rows.Count; i++) _highlights[i].SetActive(i == row);
        SkinMenuEntry entry = _entries[row];
        _name.text = EntryName(entry);
        _variant.gameObject.SetActive(entry.IsFamily);
        _count.gameObject.SetActive(entry.IsFamily);
        if (entry.IsFamily)
        {
            _variant.text = VariantName(visual);
            _count.text = _texts.Get("visuals.variantCount", entry.IndexOf(visual) + 1, entry.Variants.Count);
            float offset = Mathf.Min(_variant.preferredWidth, VisualMenuLayout.Variant.Width - 120) / 2 + 36;
            _variantLeft.anchoredPosition = new Vector2(-offset, 0);
            _variantRight.anchoredPosition = new Vector2(offset, 0);
        }
        Place(_description.rectTransform, entry.IsFamily ? VisualMenuLayout.DescriptionWithVariant : VisualMenuLayout.Description);
        CatalogSkin skin = visual.IsDefault ? null : Sheets.Catalog.Skin(visual.Skin);
        _description.fontStyle = skin == null ? FontStyle.Italic : FontStyle.Normal;
        _description.text = skin == null
            ? _texts.Get(Tab == MenuTab.Hud ? "visuals.hud.original.description" : "visuals.default.description")
            : _texts.Get("visuals.community.credit", "<color=#EBB23C>" + skin.Author.Name + "</color>");
        ShowPreview();
        _scroll = VisualMenuLayout.ScrollTo(row, _slots.Count, _scroll);
        Layout();
    }

    /// <summary>Draws the browsed skin's preview again, after its file arrived.</summary>
    public void ShowPreview()
    {
        // The game's HUD is drawn from the game itself, as the HUD lays it out.
        bool originalHud = Tab == MenuTab.Hud && Browsed.IsDefault;
        _preview.gameObject.SetActive(!originalHud);
        _hudPreview.gameObject.SetActive(originalHud);
        if (originalHud) _hudPreview.Show(_hud.OriginalAtlas, _hud.OriginalOrb);
        else _preview.Show(Sheets, Browsed);
    }

    public void Highlight(SkinChoice visual) => Screen.defaultHighlight = RowOf(visual);

    public MenuButton RowOf(SkinChoice visual) => _rows[Math.Max(0, SkinMenu.RowOf(_entries, visual))];

    public MenuButton AutoDownloadButton => _auto;

    /// <summary>Shows the next or previous variant of the browsed family; false when it has only one.</summary>
    public bool Cycle(int direction)
    {
        int row = SkinMenu.RowOf(_entries, Browsed);
        if (row < 0 || !_entries[row].IsFamily) return false;
        _browse(_entries[row].Step(Browsed, direction));
        return true;
    }

    public void Flash() => _flash.color = new Color(1, 1, 1, 0.6f);

    /// <summary>The author's page of a skin, or null for the game's knight and skins without one.</summary>
    public string Source(SkinChoice visual) => visual.IsDefault ? null : Sheets.Catalog.Skin(visual.Skin)?.SourceUrl;

    private string EntryName(SkinMenuEntry entry) => entry.Skin == 0
        ? _texts.Get(Tab == MenuTab.Hud ? "visuals.hud.original.name" : "visuals.default.name")
        : CatalogText.In(Sheets.Catalog.Skin(entry.Skin)?.Name, GameLanguage.Current()) ?? entry.Skin.ToString();

    private string VariantName(SkinChoice visual) =>
        CatalogText.In(Sheets.Catalog.Find(visual)?.Name, GameLanguage.Current()) ?? visual.Variant.ToString();

    private void AddRow(SkinMenuEntry entry, SkinChoice shown)
    {
        MenuBox box = VisualMenuLayout.List;
        int index = _rows.Count;
        MenuButton row = Button(_list, "Visual" + entry.Skin, new MenuBox(box.X, box.Y, box.Width - 40, 80), () => _onConfirm(_shown[index]), _onBack, 38);
        Text label = row.GetComponentInChildren<Text>();
        label.alignment = TextAnchor.MiddleLeft;
        label.resizeTextForBestFit = true; label.resizeTextMinSize = 26; label.resizeTextMaxSize = 38;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.supportRichText = true;
        label.rectTransform.sizeDelta = new Vector2(box.Width - 120, 48);
        label.rectTransform.anchoredPosition = new Vector2(10, 0);
        GameObject highlight = Selection(row.transform, box.Width - 40, 72);
        highlight.transform.SetAsFirstSibling();
        row.OnSelected += _ => _browse(_shown[index]);
        _slots.Add((RectTransform)row.transform);
        _rows.Add(row); _highlights.Add(highlight); _shown.Add(shown);
    }

    /// <summary>Scrolls the list by the mouse wheel's notches, without changing the browsed skin.</summary>
    public void Wheel(float notches)
    {
        _scroll = VisualMenuLayout.ScrollBy(_slots.Count, _scroll, notches);
        Layout();
    }

    /// <summary>Scrolls the list so the thumb's centre follows the pointer on the track.</summary>
    private void DragTo(float position)
    {
        float max = VisualMenuLayout.MaxScroll(_slots.Count);
        if (max <= 0) return;
        float track = VisualMenuLayout.ScrollTrack.Height;
        float size = track * VisualMenuLayout.List.Height / (VisualMenuLayout.List.Height + max);
        float travel = Mathf.Clamp01((position * track - size / 2) / (track - size));
        _scroll = travel * max;
        Layout();
    }

    /// <summary>Places the list for the current scroll and the actions for the browsed skin.</summary>
    private void Layout()
    {
        for (int i = 0; i < _slots.Count; i++) Place(_slots[i], VisualMenuLayout.Row(i, _slots.Count, _scroll));
        if (_offline.gameObject.activeSelf)
        {
            MenuBox note = VisualMenuLayout.Row(_slots.IndexOf(_offline.rectTransform), _slots.Count, _scroll);
            Place(_offline.rectTransform, new MenuBox(note.X + 36, note.Y, note.Width - 50, note.Height * 2));
        }
        float max = VisualMenuLayout.MaxScroll(_slots.Count);
        _track.gameObject.SetActive(max > 0);
        if (max > 0)
        {
            float track = VisualMenuLayout.ScrollTrack.Height;
            float size = track * VisualMenuLayout.List.Height / (VisualMenuLayout.List.Height + max);
            _thumb.sizeDelta = new Vector2(VisualMenuLayout.ScrollTrack.Width + 4, size);
            _thumb.anchoredPosition = new Vector2(0, track / 2 - size / 2 - (track - size) * _scroll / max);
        }
        bool source = BrowsingWithSource;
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
            // Left and right switch tabs, so the list is left only upwards to the option above it and downwards to
            // the buttons, which lead back to the option above the list.
            selectOnUp = i == 0 ? _auto : _rows[i - 1],
            selectOnDown = i == _rows.Count - 1 ? _confirm : _rows[i + 1],
        };
        _auto.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = _confirm, selectOnDown = _rows[0] };
        MenuButton afterConfirm = source ? _source : _back;
        _confirm.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = _back, selectOnRight = afterConfirm, selectOnUp = current, selectOnDown = _auto };
        _source.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = _confirm, selectOnRight = _back, selectOnUp = current, selectOnDown = _auto };
        _back.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = afterConfirm, selectOnRight = _confirm, selectOnUp = current, selectOnDown = _auto };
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

    private const string LanternSprite = "Lumafly_Lantern0000";
    private static Sprite s_selection;

    // A rounded box that stretches to any row without bending its corners.
    private static Sprite SelectionSprite => s_selection ? s_selection : s_selection = Sliced(EmbeddedSprite.Load("Sincroniza.Visuals.menu.Selection.png"), 12);

    private static Sprite Sliced(Sprite sprite, float border) => sprite == null ? null
        : Sprite.Create(sprite.texture, sprite.rect, Vector2.one / 2, 100, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));

    internal static RectTransform Cursor(Transform parent, string name, int direction)
    {
        Image cursor = UiFactory.Image(parent, name, DrawnSprites.Arrow, Palette.Amber, Vector2.zero, new Vector2(34, 34));
        cursor.rectTransform.localScale = new Vector3(direction, 1, 1);
        cursor.raycastTarget = false;
        return cursor.rectTransform;
    }

    private static GameObject Selection(Transform parent, float width, float height)
    {
        Image box = UiFactory.Image(parent, "Selection", SelectionSprite, Color.white, Vector2.zero, new Vector2(width, height));
        box.type = Image.Type.Sliced;
        box.raycastTarget = false;
        box.gameObject.SetActive(false);
        return box.gameObject;
    }
}
