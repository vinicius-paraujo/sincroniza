using System.Reflection;
using Hkmp.Api.Client;
using Modding;
using Sincroniza.Debug.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Reaches HKMP's multiplayer menu by reflection, so a scenario presses its buttons the way a person would,
/// with the port already filled in from HKMP's settings. Both test copies share those settings, so each
/// scenario types its own username; HKMP refuses a second player with the same name. The fields are HKMP
/// internals and only the development mod touches them.
/// </summary>
public sealed class HkmpMenu
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private readonly object _connectInterface;
    private object _uiManager;
    private readonly object _netClient;
    private readonly object _serverSettings;
    public IClientManager ClientManager { get; private set; }

    private HkmpMenu(object connectInterface, object netClient, object serverSettings)
    {
        _connectInterface = connectInterface;
        _netClient = netClient;
        _serverSettings = serverSettings;
    }

    /// <exception cref="ScenarioException">HKMP is missing or its internals changed.</exception>
    public static HkmpMenu Find()
    {
        IMod mod = ModHooks.GetMod("HKMP") ?? throw new ScenarioException("HKMP is not loaded.");
        object gameManager = Field(mod, "_gameManager");
        object clientManager = Field(gameManager, "ClientManager");
        object uiManager = Field(clientManager, "_uiManager");
        object serverSettings = Field(Field(gameManager, "ServerManager"), "InternalServerSettings");
        return new HkmpMenu(Field(uiManager, "_connectInterface"), Field(gameManager, "NetClient"), serverSettings)
        {
            _uiManager = uiManager,
            ClientManager = (IClientManager)clientManager,
        };
    }

    /// <summary>Opens the multiplayer screen from the main menu, as its button does, for a screenshot.</summary>
    public void Open() => UIManager.instance.StartCoroutine((System.Collections.IEnumerator)_uiManager.GetType().GetMethod("GoToMultiplayerMenu", Instance).Invoke(_uiManager, null));

    /// <summary>
    /// Shows a mode of the menu for a screenshot, presses one of the host's options, connects
    /// to this machine on the port already typed, or shows the error of pressing
    /// Connect with no address.
    /// </summary>
    public void Preview(string state)
    {
        switch (state)
        {
            case string port when port.StartsWith("port:"): Type("_portInput", port.Substring(5)); return;
            case "defaultPort": Type("_portInput", "26950"); return;
            case "global": Press("_globalCard"); return;
            case "room": Press("_roomCard"); return;
            case "pvp": Press("_pvpSwitch"); return;
            case "pointRoom": Point("_roomCard", ExecuteEvents.pointerEnterHandler); return;
            case "leaveRoom": Point("_roomCard", ExecuteEvents.pointerExitHandler); return;
            case "pointOpen": Point("_serverButton", ExecuteEvents.pointerEnterHandler); return;
            case "clickOpen":
                Point("_serverButton", ExecuteEvents.pointerDownHandler);
                Point("_serverButton", ExecuteEvents.pointerUpHandler);
                return;
            case "connect": PressConnect("127.0.0.1", "Turtle"); return;
            case "portInUse": ShowHostingFailure("hostPortInUse"); return;
            case "localFailed": ShowHostingFailure("hostLocalFailed"); return;
        }
        if (state == "host")
        {
            _connectInterface.GetType().GetMethod("SetHostMode", Instance).Invoke(_connectInterface, new object[] { true });
            return;
        }
        Field(_connectInterface, "_addressInput").GetType().GetMethod("SetInput", Instance).Invoke(Field(_connectInterface, "_addressInput"), new object[] { "" });
        _connectInterface.GetType().GetMethod("OnConnectButtonPressed", Instance).Invoke(_connectInterface, null);
    }

    // Shows a reason hosting ended, as the host mode does.
    private void ShowHostingFailure(string key) =>
        _connectInterface.GetType().GetMethod("ShowHostingFailure", Instance).Invoke(_connectInterface, new object[] { key });

    // Sends a part of the form what the mouse would.
    private void Point<T>(string part, ExecuteEvents.EventFunction<T> handler) where T : IEventSystemHandler
    {
        object target = Field(_connectInterface, part);
        System.Type type = target.GetType();
        while (type.GetProperty("GameObject", Instance | BindingFlags.DeclaredOnly) == null && type.GetField("GameObject", Instance | BindingFlags.DeclaredOnly) == null)
            type = type.BaseType ?? throw new ScenarioException($"HKMP's {part} has no object.");
        var body = (GameObject)(type.GetProperty("GameObject", Instance)?.GetValue(target, null) ?? type.GetField("GameObject", Instance)?.GetValue(target));
        ExecuteEvents.Execute(body, new PointerEventData(EventSystem.current), handler);
    }

    // Presses an option of the host mode as a click does.
    private void Press(string part)
    {
        object pressed = Field(_connectInterface, part);
        ((System.Action)Field(pressed, "_onPress", pressed.GetType().BaseType)).Invoke();
    }

    public string Status => Property(_netClient, "ConnectionStatus").ToString();

    /// <summary>The port in the menu's port field, which hosting opens.</summary>
    public int HostPort
    {
        get
        {
            object input = Field(_connectInterface, "_portInput");
            string text = (string)input.GetType().GetMethod("GetInput", Instance).Invoke(input, null);
            return int.TryParse(text, out int port) ? port : throw new ScenarioException($"The port field holds '{text}'.");
        }
    }

    /// <summary>The state of HKMP's hosting and why the last hosting ended, as their names.</summary>
    public static (string State, string LastFailure) Hosting
    {
        get
        {
            object flow = Field(Field(ModHooks.GetMod("HKMP"), "_gameManager"), "HostingFlow");
            return (Property(flow, "State").ToString(), Property(flow, "LastFailure").ToString());
        }
    }

    public bool Connected => (bool)Property(_netClient, "IsConnected");

    public string Synchronization
    {
        get
        {
            IMod mod = ModHooks.GetMod("HKMP");
            object game = Field(mod, "_gameManager");
            object manager = Field(game, "ClientManager");
            object entities = Field(manager, "_entityManager");
            return $"full sync {Field(manager, "_fullSynchronisation")}, scene host {Property(entities, "IsSceneHost")}, determined {Property(entities, "IsSceneHostDetermined")}";
        }
    }

    /// <summary>
    /// Sets the host's choices on the server about to be hosted: no damage between players, and the given balance.
    /// HKMP keeps the last host's choices in its settings, and a test fight must not depend on them.
    /// </summary>
    public void SetHostChoices(bool balanceByRoom)
    {
        Set("IsPvpEnabled", false);
        Set("BalanceFightsByRoom", balanceByRoom);
    }

    /// <summary>One of the host's choices as the server about to be hosted will use it.</summary>
    public bool HostChoice(string setting) => (bool)Setting(setting).GetValue(_serverSettings, null);

    private void Set(string setting, bool value) => Setting(setting).SetValue(_serverSettings, value, null);

    private PropertyInfo Setting(string name) => _serverSettings.GetType().GetProperty(name, Instance)
        ?? throw new ScenarioException($"HKMP's server settings have no {name}.");

    /// <summary>Types the username and presses "Host", which opens the save selection; loading a slot then starts the server.</summary>
    public void PressHost(string username, string port = null)
    {
        Type("_usernameInput", username);
        if (port != null) Type("_portInput", port);
        Call("OnStartButtonPressed");
    }

    /// <summary>Types the username and address and presses "Connect". Without a port, the menu keeps the one HKMP filled in.</summary>
    public void PressConnect(string address, string username, string port = null)
    {
        Type("_usernameInput", username);
        Type("_addressInput", address);
        if (port != null) Type("_portInput", port);
        Call("OnConnectButtonPressed");
    }

    /// <summary>What HKMP does when the player quits to the menu: hosting is left, then the client disconnects.</summary>
    public void Leave()
    {
        object flow = Field(ModHooks.GetMod("HKMP"), "_gameManager").GetType().GetField("HostingFlow", Instance)
            .GetValue(Field(ModHooks.GetMod("HKMP"), "_gameManager"));
        flow.GetType().GetMethod("Leave", Instance).Invoke(flow, null);
        ClientManager.Disconnect();
    }

    private void Type(string inputField, string text)
    {
        object input = Field(_connectInterface, inputField);
        input.GetType().GetMethod("SetInput", Instance).Invoke(input, new object[] { text });
    }

    private void Call(string method)
    {
        MethodInfo info = _connectInterface.GetType().GetMethod(method, Instance)
                   ?? throw new ScenarioException($"HKMP's menu has no {method}.");
        info.Invoke(_connectInterface, null);
    }

    private static object Field(object owner, string name, System.Type declaring = null)
    {
        FieldInfo field = (declaring ?? owner.GetType()).GetField(name, Instance)
                    ?? throw new ScenarioException($"HKMP has no field {owner.GetType().Name}.{name}.");
        return field.GetValue(owner) ?? throw new ScenarioException($"HKMP's {owner.GetType().Name}.{name} is not set.");
    }

    private static object Property(object owner, string name) =>
        owner.GetType().GetProperty(name, Instance)?.GetValue(owner, null)
        ?? throw new ScenarioException($"HKMP has no property {owner.GetType().Name}.{name}.");
}
