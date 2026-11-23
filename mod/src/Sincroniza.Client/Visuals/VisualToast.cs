using Sincroniza.Client.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Visuals;

/// <summary>A short message in the top corner of the game, over the world and the pause menu.</summary>
internal sealed class VisualToast : MonoBehaviour
{
    private const float Visible = 7f, Fade = 0.6f;
    private CanvasGroup _group;
    private Text _title, _body;
    private float _shownAt = -100f;

    public static VisualToast Create()
    {
        Canvas canvas = UiFactory.Canvas("Sincroniza Skin Notice", 30000);
        VisualToast toast = canvas.gameObject.AddComponent<VisualToast>();
        toast._group = canvas.GetComponent<CanvasGroup>();
        toast._group.alpha = 0;
        toast._group.interactable = toast._group.blocksRaycasts = false;
        RectTransform panel = UiFactory.Node(canvas.transform, "Panel", Vector2.one, new Vector2(-370, -110), new Vector2(660, 150));
        panel.gameObject.AddComponent<Image>().color = new Color(0.024f, 0.027f, 0.04f, 0.88f);
        panel.GetComponent<Image>().raycastTarget = false;
        UiFactory.Image(panel, "Edge", null, Palette.Amber, new Vector2(-328.5f, 0), new Vector2(3, 150));
        toast._title = UiFactory.Text(panel, "Title", GameFonts.Title, 22, Palette.Amber, new Vector2(0, 46), new Vector2(600, 30));
        toast._title.alignment = TextAnchor.MiddleLeft;
        toast._body = UiFactory.Text(panel, "Body", GameFonts.Body, 25, Palette.LilacWhite, new Vector2(0, -16), new Vector2(600, 96));
        toast._body.alignment = TextAnchor.UpperLeft;
        toast._body.horizontalOverflow = HorizontalWrapMode.Wrap;
        return toast;
    }

    public void Show(string title, string body)
    {
        _title.text = title;
        _body.text = body;
        _shownAt = Time.unscaledTime;
    }

    private void Update()
    {
        float age = Time.unscaledTime - _shownAt;
        _group.alpha = age < Visible ? Mathf.Clamp01(age / Fade) : Mathf.Clamp01(1 - (age - Visible) / Fade);
    }
}
