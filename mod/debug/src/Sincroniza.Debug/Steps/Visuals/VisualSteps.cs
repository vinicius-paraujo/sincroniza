using System.Linq;
using Sincroniza.Client.Visuals;
using Sincroniza.Debug.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sincroniza.Debug.Steps;

public sealed class VisualMenuStep : IStep
{
    private readonly string _action;
    private readonly byte _visual;
    private int _phase;
    private byte _before;
    public VisualMenuStep(string action, byte visual) { _action = action; _visual = visual; }
    public string Description => $"visuals menu: {_action}, visual {_visual}";
    public void Start() { }
    public StepResult Poll()
    {
        UIManager ui = UIManager.instance;
        VisualClient client = Object.FindObjectOfType<VisualClient>();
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
            return client.Sheets.Available.Take(3).SequenceEqual(new byte[] { 0, 1, 2 })
                ? StepResult.Succeeded($"pause entry, the three built-in skins and {client.Sheets.Available.Count - 3} pack skins available")
                : StepResult.Failed("expected Default, Silly Knight and Patriot Knight");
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
            // Steps through a family's variants as left and right would; the number is how many steps forward.
            VisualMenu menu = Object.FindObjectOfType<VisualMenu>();
            object view = typeof(VisualMenu).GetField("_view", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(menu);
            if (view == null) return StepResult.Failed("the skins menu is not open");
            byte before = client.Selected;
            for (int i = 0; i < _visual; i++)
                if (!(bool)view.GetType().GetMethod("Cycle").Invoke(view, new object[] { 1 })) return StepResult.Failed("the browsed skin has no variants");
            string Shown(string name) => ui.UICanvas.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == name && t.gameObject.activeInHierarchy)?.text;
            return client.Selected != before ? StepResult.Failed("changing the variant applied it")
                : StepResult.Succeeded($"name: {Shown("Name")} | variant: {Shown("Variant")} | browsed: {view.GetType().GetProperty("Browsed").GetValue(view, null)}");
        }
        if (_action == "missingNotice")
        {
            var notice = GameObject.Find("Sincroniza Skin Notice");
            CanvasGroup group = notice?.GetComponent<CanvasGroup>();
            return group != null && group.alpha > 0.5f
                ? StepResult.Succeeded("notice: " + string.Join(" | ", notice.GetComponentsInChildren<Text>().Select(t => t.text)))
                : StepResult.Waiting("waiting for the missing skin notice");
        }
        MenuButton choice = ui.UICanvas.GetComponentsInChildren<MenuButton>(true).FirstOrDefault(b => b.name == "Visual" + _visual);
        if (choice == null || !choice.gameObject.activeInHierarchy) return StepResult.Waiting("waiting for the visual row");
        if (_action == "apply")
        {
            choice.OnSubmit(data);
            return client.Selected == _visual ? StepResult.Succeeded() : StepResult.Failed("confirmation did not apply the visual");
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
    private readonly byte _visual;
    private readonly string _username;
    private float _since = -1f;
    public ExpectVisualStep(byte visual, string username) { _visual = visual; _username = username; }
    public string Description => $"expect visual {_visual} on {_username ?? "the local player"}";
    public void Start() { }
    public StepResult Poll()
    {
        VisualClient client = Object.FindObjectOfType<VisualClient>();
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
