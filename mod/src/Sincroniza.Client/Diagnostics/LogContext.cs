using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Logging;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Sincroniza.Client.Diagnostics
{
    /// <summary>
    /// Gives each line of the session file the room and this copy's role in it, and puts the player's name in
    /// the file name. Unity can only be read on the main thread, while network threads also write, so the
    /// context is refreshed every frame and the lines read the last value.
    /// </summary>
    public sealed class LogContext : MonoBehaviour
    {
        private IClientManager _manager;
        private INetClient _network;
        private FileLog _file;
        private volatile string _current = "-";

        public static void Attach(IClientManager manager, INetClient network, FileLog file)
        {
            var host = new GameObject("Sincroniza Log Context");
            DontDestroyOnLoad(host);
            var context = host.AddComponent<LogContext>();
            context._manager = manager;
            context._network = network;
            context._file = file;
            file.Context = () => context._current;
            manager.ConnectEvent += () => file.Label(manager.Username);
        }

        private void Update()
        {
            var scene = UnitySceneManager.GetActiveScene().name;
            var role = !_network.IsConnected ? "offline" : _manager.IsSceneHost ? "host" : "client";
            var next = scene + " " + role;
            if (next != _current) _current = next;
        }
    }
}
