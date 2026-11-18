using Sincroniza.Client.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sincroniza.Client.Visuals
{
    public sealed class VisualButtonHint : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        private bool _cancel;
        private Image _image;
        private Text _symbol, _label;

        public static void Attach(MenuButton button, bool cancel)
        {
            var hint = button.gameObject.AddComponent<VisualButtonHint>();
            hint._cancel = cancel;
            hint._label = button.GetComponentInChildren<Text>();
            hint._image = UiFactory.Image(button.transform, "Binding", null, Color.white, Vector2.zero, new Vector2(40, 40));
            hint._image.preserveAspect = true;
            hint._symbol = UiFactory.Text(hint._image.transform, "Symbol", GameFonts.Title, 22, Palette.LilacWhite, Vector2.zero, new Vector2(80, 40));
        }

        private void Update()
        {
            var input = InputHandler.Instance;
            var skins = UIManager.instance?.uiButtonSkins;
            if (input == null || skins == null) return;
            // These are the game's menu actions, including its controller convention and active input device.
            var skin = skins.GetButtonSkinFor(_cancel ? input.inputActions.menuCancel : input.inputActions.menuSubmit);
            _image.sprite = skin?.sprite;
            _image.enabled = skin?.sprite != null;
            _symbol.text = skin?.symbol ?? string.Empty;
            var iconWidth = skin?.sprite == null ? 0 : Mathf.Clamp(40 * skin.sprite.rect.width / skin.sprite.rect.height, 40, 80);
            var labelWidth = _label.preferredWidth;
            var width = iconWidth + 11.52f + labelWidth;
            _image.rectTransform.sizeDelta = new Vector2(iconWidth, 40);
            _image.rectTransform.anchoredPosition = new Vector2((iconWidth - width) / 2, 0);
            _label.rectTransform.sizeDelta = new Vector2(labelWidth, 48);
            _label.rectTransform.anchoredPosition = new Vector2((width - labelWidth) / 2, 0);
        }

        public void OnSelect(BaseEventData data) => _label.color = Palette.Amber;
        public void OnDeselect(BaseEventData data) => _label.color = Palette.LilacWhite;
    }
}
