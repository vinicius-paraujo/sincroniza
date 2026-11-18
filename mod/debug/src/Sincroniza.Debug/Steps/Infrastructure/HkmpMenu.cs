using System.Reflection;
using Hkmp.Api.Client;
using Modding;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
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
            var mod = ModHooks.GetMod("HKMP") ?? throw new ScenarioException("HKMP is not loaded.");
            var gameManager = Field(mod, "_gameManager");
            var clientManager = Field(gameManager, "ClientManager");
            var uiManager = Field(clientManager, "_uiManager");
            var serverSettings = Field(Field(gameManager, "ServerManager"), "InternalServerSettings");
            return new HkmpMenu(Field(uiManager, "_connectInterface"), Field(gameManager, "NetClient"), serverSettings)
            {
                ClientManager = (IClientManager)clientManager,
            };
        }

        /// <summary>Shows the host mode, or the error of pressing Connect with no address, for a screenshot.</summary>
        public void Preview(string state)
        {
            if (state == "host")
            {
                _connectInterface.GetType().GetMethod("SetHostMode", Instance).Invoke(_connectInterface, new object[] { true });
                return;
            }
            Field(_connectInterface, "_addressInput").GetType().GetMethod("SetInput", Instance).Invoke(Field(_connectInterface, "_addressInput"), new object[] { "" });
            _connectInterface.GetType().GetMethod("OnConnectButtonPressed", Instance).Invoke(_connectInterface, null);
        }

        public string Status => Property(_netClient, "ConnectionStatus").ToString();

        public bool Connected => (bool)Property(_netClient, "IsConnected");

        public string Synchronization
        {
            get
            {
                var mod = ModHooks.GetMod("HKMP");
                var game = Field(mod, "_gameManager");
                var manager = Field(game, "ClientManager");
                var entities = Field(manager, "_entityManager");
                return $"full sync {Field(manager, "_fullSynchronisation")}, scene host {Property(entities, "IsSceneHost")}, determined {Property(entities, "IsSceneHostDetermined")}";
            }
        }

        /// <summary>
        /// Turns off damage between players on the server about to be hosted. HKMP keeps the last host's
        /// choice in its settings, and a test fight must not depend on it.
        /// </summary>
        public void DisablePvp()
        {
            var property = _serverSettings.GetType().GetProperty("IsPvpEnabled", Instance)
                           ?? throw new ScenarioException("HKMP's server settings have no IsPvpEnabled.");
            property.SetValue(_serverSettings, false, null);
        }

        /// <summary>Types the username and presses "Host", which opens the save selection; loading a slot then starts the server.</summary>
        public void PressHost(string username)
        {
            Type("_usernameInput", username);
            Call("OnStartButtonPressed");
        }

        /// <summary>Types the username and address and presses "Connect"; the port comes from the menu as HKMP filled it.</summary>
        public void PressConnect(string address, string username)
        {
            Type("_usernameInput", username);
            Type("_addressInput", address);
            Call("OnConnectButtonPressed");
        }

        public void StopHostedServer()
        {
            var manager = Field(Field(ModHooks.GetMod("HKMP"), "_gameManager"), "ServerManager");
            manager.GetType().GetMethod("Stop", Instance).Invoke(manager, null);
        }

        private void Type(string inputField, string text)
        {
            var input = Field(_connectInterface, inputField);
            input.GetType().GetMethod("SetInput", Instance).Invoke(input, new object[] { text });
        }

        private void Call(string method)
        {
            var info = _connectInterface.GetType().GetMethod(method, Instance)
                       ?? throw new ScenarioException($"HKMP's menu has no {method}.");
            info.Invoke(_connectInterface, null);
        }

        private static object Field(object owner, string name)
        {
            var field = owner.GetType().GetField(name, Instance)
                        ?? throw new ScenarioException($"HKMP has no field {owner.GetType().Name}.{name}.");
            return field.GetValue(owner) ?? throw new ScenarioException($"HKMP's {owner.GetType().Name}.{name} is not set.");
        }

        private static object Property(object owner, string name) =>
            owner.GetType().GetProperty(name, Instance)?.GetValue(owner, null)
            ?? throw new ScenarioException($"HKMP has no property {owner.GetType().Name}.{name}.");
    }
}
