using System.IO;
using System.Linq;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using Sincroniza.Debug.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sincroniza.Debug.Steps;

/// <summary>Turns the automatic download of other players' skins on or off, as the menu's checkbox does.</summary>
public sealed class SkinOptionStep : IStep
{
    private readonly bool _automatic;
    public SkinOptionStep(bool automatic) => _automatic = automatic;
    public string Description => $"automatic download of other players' skins {(_automatic ? "on" : "off")}";
    public void Start() { }
    public StepResult Poll()
    {
        VisualDriver client = Object.FindObjectOfType<VisualDriver>();
        if (client == null) return StepResult.Waiting("waiting for the visuals client");
        client.Settings.AutoDownloadOthers = _automatic;
        return StepResult.Succeeded();
    }
}

/// <summary>Deletes a skin's images from this copy's cache, so the scenario starts without them.</summary>
public sealed class ForgetSkinStep : IStep
{
    private readonly SkinChoice _visual;
    public ForgetSkinStep(SkinChoice visual) => _visual = visual;
    public string Description => $"forget the downloaded files of skin {_visual}";
    public void Start() { }
    public StepResult Poll()
    {
        VisualDriver client = Object.FindObjectOfType<VisualDriver>();
        if (client == null) return StepResult.Waiting("waiting for the visuals client");
        CatalogVariant variant = client.Sheets.Catalog.Find(_visual);
        if (variant == null) return StepResult.Waiting($"waiting for a catalog that lists {_visual}");
        string folder = Path.Combine(Path.Combine(Path.GetDirectoryName(typeof(VisualDriver).Assembly.Location), VisualComposition.CacheFolderName), "files");
        int deleted = 0;
        foreach (CatalogFile file in variant.Files)
        {
            string path = Path.Combine(folder, file.Sha256 + ".png");
            if (!File.Exists(path)) continue;
            File.Delete(path);
            deleted++;
        }
        client.Sheets.FilesChanged();
        return StepResult.Succeeded($"{deleted} files deleted");
    }
}

/// <summary>
/// Drives the requests for other players' skins: waits for the notice, opens the pause menu until the question
/// shows, and answers it with either button.
/// </summary>
public sealed class SkinRequestsStep : IStep
{
    private const string ScreenName = "SincronizaSkinRequests";
    private readonly string _kind;
    private int _phase;
    public SkinRequestsStep(string kind) => _kind = kind;
    public string Description => $"skin requests: {_kind}";
    public void Start() { }
    public StepResult Poll()
    {
        UIManager ui = UIManager.instance;
        if (ui == null) return StepResult.Waiting("waiting for the interface");
        switch (_kind)
        {
            case "announced":
                var notice = GameObject.Find("Sincroniza Skin Notice");
                CanvasGroup group = notice?.GetComponent<CanvasGroup>();
                return group != null && group.alpha > 0.5f
                    ? StepResult.Succeeded("notice: " + string.Join(" | ", notice.GetComponentsInChildren<Text>().Select(t => t.text).ToArray()))
                    : StepResult.Waiting("waiting for the notice");
            case "ask":
                if (_phase == 0)
                {
                    if (!GameManager.instance.isPaused) ui.TogglePauseGame();
                    _phase++;
                    return StepResult.Waiting("pausing");
                }
                Transform dialog = Screen()?.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Dialog");
                return dialog != null && dialog.gameObject.activeInHierarchy && ui.menuState == GlobalEnums.MainMenuState.DYNAMIC_MENU
                    ? StepResult.Succeeded("question: " + string.Join(" | ", dialog.GetComponentsInChildren<Text>().Select(t => t.text.Replace("\n", " / ")).ToArray()))
                    : StepResult.Waiting("waiting for the question");
            case "download":
            case "decline":
                if (_phase == 0)
                {
                    MenuButton button = Screen()?.GetComponentsInChildren<MenuButton>(true)
                        .FirstOrDefault(b => b.name == (_kind == "download" ? "Primary" : "Secondary") && b.gameObject.activeInHierarchy);
                    if (button == null) return StepResult.Waiting("waiting for the answer button");
                    button.OnSubmit(new BaseEventData(EventSystem.current));
                    _phase++;
                    return StepResult.Waiting("answering");
                }
                if (_phase == 1)
                {
                    if (ui.menuState != GlobalEnums.MainMenuState.PAUSE_MENU || !GameManager.instance.inputHandler.acceptingInput)
                        return StepResult.Waiting("waiting for the pause menu");
                    ui.TogglePauseGame();
                    _phase++;
                    return StepResult.Waiting("resuming");
                }
                return GameManager.instance.isPaused ? StepResult.Waiting("resuming") : StepResult.Succeeded();
            case "none":
                // Nothing may be asked: the pause menu stays where it is.
                return Screen() != null && Screen().gameObject.activeInHierarchy ? StepResult.Failed("the question was shown") : StepResult.Succeeded();
            default:
                return StepResult.Failed("unknown skin requests action");
        }
    }

    private static Transform Screen() =>
        UIManager.instance.UICanvas.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == ScreenName);
}
