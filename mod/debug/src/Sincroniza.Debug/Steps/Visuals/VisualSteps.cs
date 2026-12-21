using System.Linq;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Visuals;
using Sincroniza.Debug.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sincroniza.Debug.Steps;

public sealed class VisualMenuStep : IStep
{
    private static object MenuState(VisualDriver client)
    {
        object menu = typeof(VisualDriver).GetField("_menu", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(client);
        return menu.GetType().GetProperty("StateName").GetValue(menu, null);
    }

    private readonly string _action;
    private readonly SkinChoice _visual;
    private int _phase;
    private SkinChoice _before;
    private string _path = string.Empty;
    public VisualMenuStep(string action, SkinChoice visual) { _action = action; _visual = visual; }
    public string Description => $"visuals menu: {_action}, visual {_visual}";
    public void Start() { }
    public StepResult Poll()
    {
        UIManager ui = UIManager.instance;
        VisualDriver client = Object.FindObjectOfType<VisualDriver>();
        if (_action == "inspect")
        {
            MenuScreen screen = ui?.pauseMenuScreen;
            MenuSelectable[] buttons = screen?.controls?.GetComponentsInChildren<MenuSelectable>(true) ?? new MenuSelectable[0];
            return StepResult.Succeeded($"client {client != null}, menu {ui?.menuState}, paused {GameManager.instance.isPaused}, pause {screen?.name}, root active {screen?.gameObject.activeInHierarchy}, content {screen?.content?.name}, controls {screen?.controls?.name}; buttons: "
                + string.Join("; ", buttons.Select(b => $"{b.name} parent {b.transform.parent?.name}/{b.transform.parent?.parent?.name} active {b.gameObject.activeInHierarchy}")));
        }
        if (ui == null || client == null) return StepResult.Waiting("waiting for the visuals client");
        if (_action == "pause") { ui.TogglePauseGame(); return StepResult.Succeeded(); }
        if (_action == "cursor")
        {
            MenuSelectable selected = EventSystem.current?.currentSelectedGameObject?.GetComponent<MenuSelectable>();
            if (selected == null) return StepResult.Waiting("waiting for native selection");
            Animator[] cursors = new[] { selected.leftCursor, selected.rightCursor };
            return cursors.All(cursor => cursor != null && cursor.enabled && cursor.gameObject.activeInHierarchy
                && cursor.GetComponent<Image>().enabled && cursor.GetComponent<Image>().sprite != null && cursor.GetComponent<Image>().color.a > 0.9f)
                ? StepResult.Succeeded("both native selection cursors are visible")
                : StepResult.Waiting("waiting for opaque native cursor sprites");
        }
        var data = new BaseEventData(EventSystem.current);
        if (_action == "open")
        {
            if (_phase == 0) { if (!GameManager.instance.isPaused) ui.TogglePauseGame(); _phase++; return StepResult.Waiting("opening pause"); }
            if (_phase == 1)
            {
                MenuButton entry = ui.pauseMenuScreen.controls.GetComponentsInChildren<MenuButton>(true).FirstOrDefault(b => b.name == "SincronizaVisuals");
                if (entry == null || !entry.gameObject.activeInHierarchy) return StepResult.Waiting("waiting for the native pause entry");
                entry.OnSubmit(data); _phase++; return StepResult.Waiting("opening skins");
            }
            if (ui.menuState != GlobalEnums.MainMenuState.DYNAMIC_MENU || !GameManager.instance.inputHandler.acceptingInput)
                return StepResult.Waiting("waiting for the skins screen");
            object opened = client.OpenMenuView;
            int rows = opened == null ? 0 : ((System.Collections.ICollection)opened.GetType().GetProperty("Entries").GetValue(opened, null)).Count;
            return rows > 0
                ? StepResult.Succeeded($"pause entry and {rows} rows: the game's knight and {rows - 1} catalog skins, revision {client.Sheets.Catalog.Revision}")
                : StepResult.Waiting($"waiting for the rows of the skins screen (view {(opened == null ? "not open" : opened.GetType().Name)}, menu state {MenuState(client)}, ui {ui.menuState})");
        }
        if (_action == "close")
        {
            if (_phase == 0)
            {
                ui.UILeaveDynamicMenu(ui.pauseMenuScreen, GlobalEnums.MainMenuState.PAUSE_MENU);
                _phase++; return StepResult.Waiting("returning to pause");
            }
            if (_phase == 1)
            {
                if (ui.menuState != GlobalEnums.MainMenuState.PAUSE_MENU || !GameManager.instance.inputHandler.acceptingInput)
                    return StepResult.Waiting("waiting for pause");
                ui.TogglePauseGame(); _phase++; return StepResult.Waiting("resuming");
            }
            return !GameManager.instance.isPaused ? StepResult.Succeeded() : StepResult.Waiting("resuming");
        }
        if (_action == "dialogPrimary" || _action == "dialogSecondary" || _action == "source")
        {
            string name = _action == "source" ? "Source" : _action == "dialogPrimary" ? "Primary" : "Secondary";
            MenuButton button = ui.UICanvas.GetComponentsInChildren<MenuButton>(true).FirstOrDefault(b => b.name == name && b.gameObject.activeInHierarchy);
            if (button == null) return StepResult.Waiting($"waiting for the {name} button");
            // The secondary answer of the source dialog is Back, so no browser opens during a scenario.
            button.OnSubmit(data);
            return StepResult.Succeeded($"{name} submitted");
        }
        if (_action == "dialogOpen")
        {
            Transform dialog = ui.UICanvas.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Dialog");
            return dialog != null && dialog.gameObject.activeInHierarchy
                ? StepResult.Succeeded("dialog: " + string.Join(" | ", dialog.GetComponentsInChildren<Text>().Select(t => t.text.Replace("\n", " "))))
                : StepResult.Waiting("waiting for the dialog");
        }
        if (_action == "cycle")
        {
            // Steps through a family's variants as left and right would; the skin number is how many steps forward.
            object view = client.OpenMenuView;
            if (view == null) return StepResult.Failed("the skins menu is not open");
            SkinChoice before = client.Selected;
            for (int i = 0; i < _visual.Skin; i++)
                if (!(bool)view.GetType().GetMethod("Cycle").Invoke(view, new object[] { 1 })) return StepResult.Failed("the browsed skin has no variants");
            string Shown(string name) => ui.UICanvas.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == name && t.gameObject.activeInHierarchy)?.text;
            return client.Selected != before ? StepResult.Failed("changing the variant applied it")
                : StepResult.Succeeded($"name: {Shown("Name")} | variant: {Shown("Variant")} | browsed: {view.GetType().GetProperty("Browsed").GetValue(view, null)}");
        }
        if (_action == "autoDownload")
        {
            // Lets other players' skins and HUDs download without asking, as the menu's lantern does.
            client.Settings.AutoDownloadOthers = _visual.Skin != 0;
            return StepResult.Succeeded($"auto download {client.Settings.AutoDownloadOthers}");
        }
        if (_action == "tab")
        {
            // Skin 0 is the knight tab, 1 the HUD tab, as the tab keys would switch them.
            object view = client.OpenMenuView;
            if (view == null) return StepResult.Failed("the skins menu is not open");
            object menu = typeof(VisualDriver).GetField("_menu", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(client);
            System.Reflection.MethodInfo show = menu.GetType().GetMethod("ShowTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            show.Invoke(menu, new[] { view, System.Enum.ToObject(show.GetParameters()[1].ParameterType, (int)_visual.Skin) });
            int rows = ((System.Collections.ICollection)view.GetType().GetProperty("Entries").GetValue(view, null)).Count;
            return StepResult.Succeeded($"tab {view.GetType().GetProperty("Tab").GetValue(view, null)}, {rows} rows, browsing {view.GetType().GetProperty("Browsed").GetValue(view, null)}");
        }
        if (_action == "down")
        {
            // Moves the selection down the rows one step per frame, as the down arrow would; the skin number is the steps.
            if (_phase >= _visual.Skin) return StepResult.Succeeded($"path {_path} -> {EventSystem.current.currentSelectedGameObject?.name}");
            Selectable current = EventSystem.current.currentSelectedGameObject?.GetComponent<Selectable>();
            Selectable next = current?.navigation.selectOnDown;
            if (next == null) return StepResult.Failed($"nothing below {current?.name}");
            _path += current.name + " ";
            next.Select();
            _phase++;
            return StepResult.Waiting("moving down");
        }
        if (_action == "missingNotice")
        {
            var notice = GameObject.Find("Sincroniza Skin Notice");
            CanvasGroup group = notice?.GetComponent<CanvasGroup>();
            return group != null && group.alpha > 0.5f
                ? StepResult.Succeeded("notice: " + string.Join(" | ", notice.GetComponentsInChildren<Text>().Select(t => t.text)))
                : StepResult.Waiting("waiting for the missing skin notice");
        }
        MenuButton choice = ui.UICanvas.GetComponentsInChildren<MenuButton>(true).FirstOrDefault(b => b.name == "Visual" + _visual.Skin);
        if (choice == null || !choice.gameObject.activeInHierarchy) return StepResult.Waiting("waiting for the visual row");
        if (_action == "apply" || _action == "submit")
        {
            // The row is browsed first, and a family is stepped to the variant before it is confirmed.
            object view = client.OpenMenuView;
            if (view == null) return StepResult.Failed("the skins menu is not open");
            choice.Select();
            for (int i = 0; i <= SkinChoice.MaxVariant && !_visual.Equals(view.GetType().GetProperty("Browsed").GetValue(view, null)); i++)
                view.GetType().GetMethod("Cycle").Invoke(view, new object[] { 1 });
            if (!_visual.Equals(view.GetType().GetProperty("Browsed").GetValue(view, null))) return StepResult.Failed($"the menu does not list {_visual}");
            choice.OnSubmit(data);
            if (_action == "submit") return StepResult.Succeeded($"submitted; wearing {client.Selected}");
            return client.Selected == _visual || client.Settings.Hud == _visual ? StepResult.Succeeded() : StepResult.Failed("confirmation did not apply the visual");
        }
        if (_action == "preview")
        {
            if (_phase == 0) { _before = client.Selected; choice.Select(); _phase++; return StepResult.Waiting("previewing"); }
            return client.Selected == _before ? StepResult.Succeeded("browsing kept the applied visual")
                : StepResult.Failed("browsing applied a visual before confirmation");
        }
        return StepResult.Failed("unknown visuals menu action");
    }
}

public sealed class ExpectVisualStep : IStep
{
    private readonly SkinChoice _visual;
    private readonly string _username;
    private float _since = -1f;
    public ExpectVisualStep(SkinChoice visual, string username) { _visual = visual; _username = username; }
    public string Description => $"expect visual {_visual} on {_username ?? "the local player"}";
    public void Start() { }
    public StepResult Poll()
    {
        VisualDriver client = Object.FindObjectOfType<VisualDriver>();
        GameObject body = _username == null ? HeroController.instance?.gameObject
            : HkmpMenu.Find().ClientManager.Players.FirstOrDefault(p => p.Username == _username && p.IsInLocalScene)?.PlayerObject;
        if (client == null || body == null) return StepResult.Waiting("waiting for the player body");
        Renderer renderer = body.GetComponent<Renderer>();
        tk2dBaseSprite sprite = body.GetComponent<tk2dBaseSprite>();
        if (renderer == null || sprite == null) return StepResult.Waiting("waiting for the player renderer");
        if (!body.activeInHierarchy || !renderer.enabled) return StepResult.Waiting("waiting for a visible player renderer");
        var block = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(block);
        bool sprint = sprite.Collection.inst == body.GetComponent<tk2dSpriteAnimator>().GetClipByName("Sprint").frames[0].spriteCollection.inst;
        Texture expected = client.Sheets.Texture(_visual, sprint) ?? sprite.GetCurrentSpriteDef().materialInst.mainTexture;
        Texture actual = block.GetTexture(Shader.PropertyToID("_MainTex")) ?? renderer.sharedMaterial.mainTexture;
        if (actual != expected) { _since = -1f; return StepResult.Waiting($"texture {actual?.name}, expected visual {_visual}"); }
        if (_since < 0f) _since = Time.unscaledTime;
        return Time.unscaledTime - _since >= 1f ? StepResult.Succeeded("renderer texture stable for one second") : StepResult.Waiting("checking texture stability");
    }
}

/// <summary>
/// Waits until a skin's images are in the cache, asking for them first, so the checks that follow do not
/// depend on how fast the site is.
/// </summary>
public sealed class SkinDownloadedStep : IStep
{
    private readonly SkinChoice _visual;
    public SkinDownloadedStep(SkinChoice visual) => _visual = visual;
    public string Description => $"skin {_visual} downloaded";
    public void Start() { }
    public StepResult Poll()
    {
        VisualDriver client = Object.FindObjectOfType<VisualDriver>();
        if (client == null) return StepResult.Waiting("waiting for the visuals client");
        if (!client.Sheets.Catalog.Lists(_visual)) return StepResult.Waiting($"waiting for a catalog that lists {_visual}");
        return client.EnsureDownloaded(_visual) ? StepResult.Succeeded() : StepResult.Waiting($"downloading {_visual}");
    }
}

/// <summary>
/// Waits until the HUD shows the chosen HUD: the game's atlas and orb for the original, and for a catalog HUD at least
/// one of them replaced, steady for a second.
/// </summary>
public sealed class ExpectHudStep : IStep
{
    private readonly SkinChoice _hud;
    private float _since = -1f;
    public ExpectHudStep(SkinChoice hud) => _hud = hud;
    public string Description => $"expect HUD {_hud}";
    public void Start() { }
    public StepResult Poll()
    {
        VisualDriver client = Object.FindObjectOfType<VisualDriver>();
        GameObject hud = GameCameras.instance?.hudCanvas;
        if (client == null || hud == null) return StepResult.Waiting("waiting for the HUD");
        object owner = typeof(VisualDriver).GetField("_hud", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(client);
        var originalAtlas = (Texture)owner.GetType().GetProperty("OriginalAtlas").GetValue(owner, null);
        var originalOrb = (Sprite)owner.GetType().GetProperty("OriginalOrb").GetValue(owner, null);
        tk2dSprite frame = hud.GetComponentsInChildren<tk2dSprite>(true).FirstOrDefault(sprite => sprite.name == "HUD_frame");
        SpriteRenderer orb = hud.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(sprite => sprite.name == "Orb Full");
        if (frame == null || orb == null || originalAtlas == null || originalOrb == null) return StepResult.Waiting("waiting for the HUD parts");
        Texture atlas = frame.GetComponent<Renderer>().sharedMaterial.mainTexture;
        bool ownAtlas = atlas != originalAtlas, ownOrb = orb.sprite != originalOrb;
        string state = $"atlas {(ownAtlas ? atlas.width + "x" + atlas.height + " own" : "game's")}, orb {(ownOrb ? orb.sprite.texture.width + "x" + orb.sprite.texture.height + " own" : "game's")}";
        bool shown = client.Settings.Hud == _hud && (_hud.IsDefault ? !ownAtlas && !ownOrb : ownAtlas || ownOrb);
        if (!shown) { _since = -1f; return StepResult.Waiting(state); }
        if (_since < 0f) _since = Time.unscaledTime;
        return Time.unscaledTime - _since >= 1f ? StepResult.Succeeded(state) : StepResult.Waiting("checking stability");
    }
}
