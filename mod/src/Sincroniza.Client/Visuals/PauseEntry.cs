using System;
using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// Adds the Visuals option to a pause menu. Every change to the game's pause menu is recorded with the way to undo it,
/// so a failure halfway through, or a later removal, leaves the native pause menu exactly as it was.
/// </summary>
internal sealed class PauseEntry
{
    private const int NativeOptions = 3;

    private readonly List<Action> _undo = new List<Action>();
    private readonly Localizer _texts;
    private MenuScreen _pause;
    private MenuButton _entry;
    private Text _label;
    private Text _title;

    public PauseEntry(Localizer texts) => _texts = texts;

    /// <summary>Whether the button is attached to this pause menu and both still exist.</summary>
    public bool IsInstalledIn(MenuScreen pause) => LiveObject.Exists(pause) && pause == _pause && LiveObject.Exists(_entry);

    /// <returns>Null when the button was attached, or why nothing was changed.</returns>
    public string TryInstall(MenuScreen pause, Action open)
    {
        try
        {
            return Install(pause, open);
        }
        catch (Exception error)
        {
            Undo();
            return error.ToString();
        }
    }

    /// <summary>Keeps the scale and the labels right for the current resolution and language.</summary>
    public void Refresh()
    {
        VisualMenuView.Fit(_pause);
        _label.text = _texts.Get("visuals.title");
        _title.text = _texts.Get("visuals.pauseTitle");
    }

    /// <summary>Removes the button and gives the pause menu back its native layout.</summary>
    public void Undo()
    {
        // Each step checks its own object: one the game already destroyed has nothing left to restore.
        for (int i = _undo.Count - 1; i >= 0; i--) _undo[i]();
        _undo.Clear();
        if (LiveObject.Exists(_entry)) UnityEngine.Object.Destroy(_entry.gameObject);
        if (LiveObject.Exists(_title)) UnityEngine.Object.Destroy(_title.transform.parent.gameObject);
        _pause = null;
        _entry = null;
        _label = null;
        _title = null;
    }

    private string Install(MenuScreen pause, Action open)
    {
        // PauseMenuButton and the API's MenuButton are siblings; preserve the native pause actions.
        PauseMenuButton[] native = pause.controls.GetComponentsInChildren<PauseMenuButton>(true).OrderBy(b => (int)b.pauseButtonType).ToArray();
        if (native.Length != NativeOptions) return $"the pause menu has {native.Length} options instead of {NativeOptions}";
        _pause = pause;
        var controls = (RectTransform)pause.controls.transform;

        // Everything is assembled before the native menu changes, so a failure here leaves it untouched.
        MenuButton entry = VisualMenuView.Button(controls, "SincronizaVisuals", VisualMenuLayout.PauseRow(1), open,
            () => UIManager.instance.TogglePauseGame(), 40);
        _entry = entry;
        entry.gameObject.SetActive(false);
        _label = entry.GetComponentInChildren<Text>();
        _label.GetComponent<ContentSizeFitter>().enabled = true;
        CopyCursor(native[0].leftCursor, entry.leftCursor);
        CopyCursor(native[0].rightCursor, entry.rightCursor);
        entry.proceed = true;
        CanvasGroup header = VisualMenuView.Group(pause.transform, "SincronizaPauseHeader");
        _title = VisualMenuView.Text(header.transform, "Title", 61, VisualMenuLayout.PauseTitle);

        Record(controls, pause, native);
        VisualMenuView.Fit(pause);
        foreach (LayoutGroup layout in controls.GetComponents<LayoutGroup>()) layout.enabled = false;
        ContentSizeFitter fitter = controls.GetComponent<ContentSizeFitter>();
        if (LiveObject.Exists(fitter)) fitter.enabled = false;
        VisualMenuView.Place(controls, VisualMenuLayout.Screen);
        var buttons = new MenuSelectable[] { native[0], entry, native[1], native[2] };
        for (int i = 0; i < buttons.Length; i++)
        {
            MenuSelectable button = buttons[i];
            VisualMenuView.Place((RectTransform)button.transform, VisualMenuLayout.PauseRow(i));
            button.GetComponentInChildren<Text>().fontSize = 40;
            button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length],
                selectOnDown = buttons[(i + 1) % buttons.Length],
            };
        }
        // The extra row needs its own space; the old fleurs were positioned for only three options.
        if (LiveObject.Exists(pause.topFleur)) pause.topFleur.gameObject.SetActive(false);
        if (LiveObject.Exists(pause.bottomFleur)) pause.bottomFleur.gameObject.SetActive(false);
        pause.topFleur = pause.bottomFleur = null;
        pause.title = header;
        pause.defaultHighlight = native[0];
        entry.gameObject.SetActive(true);
        Refresh();
        return null;
    }

    private void Record(RectTransform controls, MenuScreen pause, PauseMenuButton[] native)
    {
        Recorded(controls);
        foreach (LayoutGroup layout in controls.GetComponents<LayoutGroup>())
        {
            bool enabled = layout.enabled;
            _undo.Add(() => { if (LiveObject.Exists(layout)) layout.enabled = enabled; });
        }
        ContentSizeFitter fitter = controls.GetComponent<ContentSizeFitter>();
        if (LiveObject.Exists(fitter))
        {
            bool enabled = fitter.enabled;
            _undo.Add(() => { if (LiveObject.Exists(fitter)) fitter.enabled = enabled; });
        }
        Recorded((RectTransform)pause.transform);
        foreach (PauseMenuButton button in native)
        {
            Recorded((RectTransform)button.transform);
            Text text = button.GetComponentInChildren<Text>();
            int size = text.fontSize;
            Navigation navigation = button.navigation;
            _undo.Add(() =>
            {
                if (LiveObject.Exists(text)) text.fontSize = size;
                if (LiveObject.Exists(button)) button.navigation = navigation;
            });
        }
        CanvasGroup title = pause.title;
        Animator top = pause.topFleur, bottom = pause.bottomFleur;
        bool topActive = LiveObject.Exists(top) && top.gameObject.activeSelf;
        bool bottomActive = LiveObject.Exists(bottom) && bottom.gameObject.activeSelf;
        Selectable highlight = pause.defaultHighlight;
        _undo.Add(() =>
        {
            if (!LiveObject.Exists(pause)) return;
            pause.title = title;
            pause.topFleur = top;
            pause.bottomFleur = bottom;
            pause.defaultHighlight = highlight;
            if (LiveObject.Exists(top)) top.gameObject.SetActive(topActive);
            if (LiveObject.Exists(bottom)) bottom.gameObject.SetActive(bottomActive);
        });
    }

    private void Recorded(RectTransform rect)
    {
        Vector2 min = rect.anchorMin, max = rect.anchorMax, pivot = rect.pivot, position = rect.anchoredPosition, size = rect.sizeDelta;
        Vector3 scale = rect.localScale;
        _undo.Add(() =>
        {
            if (!LiveObject.Exists(rect)) return;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = scale;
        });
    }

    private static void CopyCursor(Animator source, Animator target)
    {
        // The live pause cursor includes the native sprite and animation state, unlike an empty API image.
        target.runtimeAnimatorController = source.runtimeAnimatorController;
        target.enabled = true;
        Image original = source.GetComponent<Image>();
        Image image = target.GetComponent<Image>();
        image.sprite = original.sprite;
        image.material = original.material;
        image.color = original.color;
        image.enabled = true;
        // The source may be selected. Apply the native hidden state after copying its visible sprite.
        target.Rebind();
        target.Update(0f);
    }
}
