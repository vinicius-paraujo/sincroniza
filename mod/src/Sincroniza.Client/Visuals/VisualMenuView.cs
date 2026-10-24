using System;
using System.Collections.Generic;
using Modding.Menu;
using Modding.Menu.Config;
using Sincroniza.Client.Ui;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Visuals {
    internal sealed class VisualMenuView {
        private readonly Localizer _texts;
        private readonly VisualSheets _sheets;
        private readonly List<MenuButton> _rows = new List<MenuButton>();
        private readonly List<GameObject> _highlights = new List<GameObject>();
        private readonly Text _title, _name, _description, _confirmLabel, _backLabel;
        private readonly VisualPreview _preview;
        private readonly Image _flash;
        public MenuScreen Screen { get; }
        public IReadOnlyList<MenuButton> Rows => _rows;

        public VisualMenuView(VisualSheets sheets, Localizer texts, Action<byte> browse, Action<byte> confirm, Action back) {
            _texts = texts; _sheets = sheets;
            // The convenience builder applies vanilla menu scaling and anchors; this screen owns one reference frame.
            var builder = new MenuBuilder("SincronizaVisualsScreen");
            Screen = builder.Screen;
            Fit(Screen);
            Screen.title = Group(Screen.transform, "Header");
            Screen.content = Group(Screen.transform, "Content");
            Screen.controls = Group(Screen.transform, "Controls");
            _title = Text(Screen.title.transform, "Title", 50, VisualMenuLayout.Title);
            Ornament(Screen.title.transform, VisualMenuLayout.Ornament);

            var root = Screen.content.transform;
            var glow = UiFactory.Image(root, "PreviewGlow", DrawnSprites.Glow, new Color(0.93f, 0.9f, 0.93f, 0.16f), Vector2.zero, Vector2.one);
            Place(glow.rectTransform, VisualMenuLayout.Preview);
            _preview = UiFactory.Node(root, "Preview", Vector2.one / 2, Vector2.zero, Vector2.one).gameObject.AddComponent<VisualPreview>();
            Place(_preview.rectTransform, VisualMenuLayout.Preview);
            _preview.raycastTarget = false;
            _name = Text(root, "Name", 46, VisualMenuLayout.Name);
            _description = Text(root, "Description", 27, VisualMenuLayout.Description, GameFonts.Body);
            _description.fontStyle = FontStyle.Italic;
            _description.horizontalOverflow = HorizontalWrapMode.Wrap;

            for (var i = 0; i < sheets.Available.Count; i++) {
                var visual = sheets.Available[i];
                var box = VisualMenuLayout.Row(i, sheets.Available.Count);
                var row = Button(root, "Visual" + visual, box, () => confirm(visual), back, 35);
                var label = row.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.MiddleLeft;
                label.resizeTextForBestFit = true; label.resizeTextMinSize = 26; label.resizeTextMaxSize = 35;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.rectTransform.sizeDelta = new Vector2(box.Width - 74, 48);
                label.rectTransform.anchoredPosition = new Vector2(13, 0);
                var highlight = Selection(row.transform, box.Width, box.Height);
                highlight.transform.SetAsFirstSibling();
                row.OnSelected += _ => browse(visual);
                _rows.Add(row); _highlights.Add(highlight);
            }
            var confirmButton = Button(Screen.controls.transform, "Confirm", VisualMenuLayout.Confirm, () => confirm(Browsed), back, 27);
            var backButton = Button(Screen.controls.transform, "Back", VisualMenuLayout.Back, back, back, 27);
            _confirmLabel = confirmButton.GetComponentInChildren<Text>();
            _backLabel = backButton.GetComponentInChildren<Text>();
            VisualButtonHint.Attach(confirmButton, false);
            VisualButtonHint.Attach(backButton, true);
            SetNavigation(confirmButton, backButton);
            Screen.defaultHighlight = _rows[0];
            _flash = UiFactory.Image(Screen.transform, "Applied", null, new Color(1, 1, 1, 0), Vector2.zero, new Vector2(1920, 1080));
            _flash.gameObject.AddComponent<VisualFlash>();
            builder.Build();
        }

        public byte Browsed { get; private set; }

        public void Refresh(byte applied) {
            _title.text = _texts.Get("visuals.title");
            _confirmLabel.text = _texts.Get("visuals.confirm");
            _backLabel.text = _texts.Get("visuals.back");
            for (var i = 0; i < _rows.Count; i++) {
                var id = _sheets.Available[i];
                _rows[i].GetComponentInChildren<Text>().text = Name(id) + (id == applied
                    ? "  <size=21><i><color=#EBB23C>" + _texts.Get("visuals.inUse") + "</color></i></size>" : string.Empty);
            }
        }

        public void Browse(byte visual) {
            Browsed = visual;
            for (var i = 0; i < _rows.Count; i++) _highlights[i].SetActive(_sheets.Available[i] == visual);
            _name.text = Name(visual);
            _description.text = _texts.Get("visuals." + VisualCatalog.Key(visual) + ".description");
            _preview.Show(_sheets, visual);
        }

        public void Highlight(byte visual) {
            for (var i = 0; i < _rows.Count; i++) if (_sheets.Available[i] == visual) Screen.defaultHighlight = _rows[i];
        }
        public void Flash() => _flash.color = new Color(1, 1, 1, 0.6f);
        private string Name(byte id) => _texts.Get("visuals." + VisualCatalog.Key(id) + ".name");

        private void SetNavigation(MenuButton confirm, MenuButton back) {
            for (var i = 0; i < _rows.Count; i++) _rows[i].navigation = new Navigation {
                mode = Navigation.Mode.Explicit, selectOnUp = _rows[(i + _rows.Count - 1) % _rows.Count],
                selectOnDown = _rows[(i + 1) % _rows.Count], selectOnRight = confirm,
            };
            confirm.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = _rows[0], selectOnRight = back, selectOnUp = _rows[0] };
            back.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = confirm, selectOnRight = _rows[0], selectOnUp = _rows[0] };
        }

        internal static void Fit(MenuScreen screen) {
            var rect = (RectTransform) screen.transform;
            var canvas = (RectTransform) rect.parent;
            var scale = VisualMenuLayout.Scale(canvas.rect.width, canvas.rect.height);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one / 2;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(1920, 1080);
            rect.localScale = new Vector3(scale, scale, 1);
        }

        internal static void Place(RectTransform rect, MenuBox box) {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one / 2;
            rect.localScale = Vector3.one;
            rect.sizeDelta = new Vector2(box.Width, box.Height);
            rect.anchoredPosition = new Vector2(box.CenterX - 960, 540 - box.CenterY);
        }

        internal static CanvasGroup Group(Transform parent, string name) {
            var node = UiFactory.Node(parent, name, Vector2.one / 2, Vector2.zero, new Vector2(1920, 1080));
            return node.gameObject.AddComponent<CanvasGroup>();
        }

        internal static Text Text(Transform parent, string name, int size, MenuBox box, Font font = null) {
            var text = UiFactory.Text(parent, name, font ?? GameFonts.Title, size, Palette.LilacWhite, Vector2.zero, Vector2.one);
            Place(text.rectTransform, box);
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        internal static void Ornament(Transform parent, MenuBox box) {
            var left = UiFactory.Image(parent, "OrnamentLeft", DrawnSprites.FadeIn, Palette.Amber, Vector2.zero, Vector2.one);
            Place(left.rectTransform, new MenuBox(box.X, box.CenterY - 1.15f, 172.8f, 2.3f));
            var right = UiFactory.Image(parent, "OrnamentRight", DrawnSprites.FadeIn, Palette.Amber, Vector2.zero, Vector2.one);
            Place(right.rectTransform, new MenuBox(box.Right - 172.8f, box.CenterY - 1.15f, 172.8f, 2.3f));
            right.transform.localRotation = Quaternion.Euler(0, 0, 180);
            var diamond = UiFactory.Image(parent, "OrnamentDiamond", DrawnSprites.SquareOutline, Palette.Amber, Vector2.zero, Vector2.one);
            Place(diamond.rectTransform, new MenuBox(box.CenterX - 6.72f, box.CenterY - 6.72f, 13.44f, 13.44f));
            diamond.transform.localRotation = Quaternion.Euler(0, 0, 45);
        }

        internal static MenuButton Button(Transform parent, string name, MenuBox box, Action submit, Action cancel, int fontSize) {
            new ContentArea(parent.gameObject, new NullContentLayout()).AddMenuButton(name, new MenuButtonConfig {
                SubmitAction = _ => submit(), CancelAction = _ => cancel(), Style = new MenuButtonStyle { TextSize = fontSize, Height = new RelLength(box.Height) },
            }, out var button);
            Place((RectTransform) button.transform, box);
            var label = button.GetComponentInChildren<Text>();
            label.GetComponent<ContentSizeFitter>().enabled = false;
            label.GetComponent<FixVerticalAlign>().enabled = false;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = Vector2.one / 2;
            label.rectTransform.sizeDelta = new Vector2(box.Width, box.Height);
            label.rectTransform.anchoredPosition = Vector2.zero;
            label.color = Palette.LilacWhite;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            // Native cursor clips can re-enable their images; custom rows and hints supply their own focus feedback.
            foreach (var animator in button.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            foreach (var image in button.GetComponentsInChildren<Image>(true)) image.enabled = false;
            var hitArea = button.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;
            button.targetGraphic = hitArea;
            button.transition = Selectable.Transition.None;
            return button;
        }

        private static GameObject Selection(Transform parent, float width, float height) {
            var root = UiFactory.Node(parent, "Selection", Vector2.one / 2, Vector2.zero, new Vector2(width, height));
            var fill = UiFactory.Image(root, "Fill", DrawnSprites.FadeIn, new Color(0.17f, 0.13f, 0.09f, 0.85f), Vector2.zero, new Vector2(width, height));
            fill.transform.localRotation = Quaternion.Euler(0, 0, 180);
            UiFactory.Image(root, "Edge", null, Palette.Amber, new Vector2(-width / 2 + 1.44f, 0), new Vector2(2.88f, height));
            var diamond = UiFactory.Image(root, "Diamond", null, Palette.Amber, new Vector2(-width / 2 + 24, 0), new Vector2(13.44f, 13.44f));
            diamond.transform.localRotation = Quaternion.Euler(0, 0, 45);
            root.gameObject.SetActive(false);
            return root.gameObject;
        }
    }
}
