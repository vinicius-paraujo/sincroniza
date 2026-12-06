using System;
using Modding.Menu;
using Sincroniza.Client.Visuals;
using UnityEngine.EventSystems;

namespace Sincroniza.Client.Skins;

/// <summary>
/// The screen the pause menu leads to when other players wear skins that are not downloaded: only a message, with
/// the requests and their size, and the two answers. Cancelling counts as refusing, so the question is not asked
/// again for the same skins.
/// </summary>
internal sealed class SkinRequestScreen
{
    private readonly VisualDialog _dialog;

    public SkinRequestScreen()
    {
        var builder = new MenuBuilder("SincronizaSkinRequests");
        Screen = builder.Screen;
        VisualMenuView.Fit(Screen);
        Screen.title = VisualMenuView.Group(Screen.transform, "Header");
        Screen.content = VisualMenuView.Group(Screen.transform, "Content");
        Screen.controls = VisualMenuView.Group(Screen.transform, "Controls");
        _dialog = new VisualDialog(Screen.transform);
        Screen.defaultHighlight = _dialog.Primary;
        builder.Build();
    }

    public MenuScreen Screen { get; }

    /// <param name="answered">Receives true for the download, false for a refusal or a cancel.</param>
    public void Ask(string title, string body, string download, string decline, Action<bool> answered)
    {
        VisualMenuView.Fit(Screen);
        bool? answer = null;
        _dialog.Show(title, body, null, download, () => answer = true, decline, () => answer = false,
            () => answered(answer == true));
        EventSystem.current?.SetSelectedGameObject(_dialog.Primary.gameObject);
    }
}
