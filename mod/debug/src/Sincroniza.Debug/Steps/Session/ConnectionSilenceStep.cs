using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Timers;
using Hkmp.Api.Server;
using Modding;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Imitates a tunnel that stalls: stops HKMP's periodic sends for a while and starts them again. Only the
    /// send timer stops, so the other side's disconnect timer keeps running exactly as it would during a real
    /// stall. On the client this silences the player towards the server; on the host it silences the server
    /// towards every other player. The step fails as soon as the session drops.
    /// </summary>
    public sealed class ConnectionSilenceStep : IStep
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly float _seconds;
        private readonly bool _server;
        private readonly string _host;
        private readonly bool _allowDrop;
        private readonly string _target;
        private List<Timer> _timers;
        private float _since;
        private int _players;

        /// <param name="host">On the server, the host's own username, whose client is left alone; null on a client.</param>
        /// <param name="allowDrop">Whether a disconnect during the silence is expected rather than a failure: a player
        /// leaving, or a scene host that reconnects to come back as a client.</param>
        public ConnectionSilenceStep(float seconds, string host, bool allowDrop, string target = null)
        {
            _seconds = seconds;
            _server = host != null;
            _host = host;
            _allowDrop = allowDrop;
            _target = target;
        }

        public string Description => $"silence the {(_server ? "server" : "client")} for {_seconds} s";

        public void Start()
        {
            _timers = _server ? ServerTimers() : new List<Timer> { SendTimer(Field(Game(), "NetClient"), "UpdateManager") };
            _players = PlayerCount();
            foreach (var timer in _timers) timer.Stop();
            _since = Time.unscaledTime;
        }

        public StepResult Poll()
        {
            if (!_allowDrop && !HkmpMenu.Find().Connected) return Resume(StepResult.Failed($"disconnected after {Elapsed:0.0} s of silence"));
            if (_server && !_allowDrop && PlayerCount() < _players) return Resume(StepResult.Failed($"a player dropped after {Elapsed:0.0} s of silence"));
            if (Elapsed < _seconds) return StepResult.Waiting($"silent for {Elapsed:0.0} s");
            return Resume(StepResult.Succeeded($"still connected after {_seconds} s of silence, {_players} players"));
        }

        private float Elapsed => Time.unscaledTime - _since;

        private StepResult Resume(StepResult result)
        {
            // Reconnection replaces the update manager; restarting its old timer would send on a dead session.
            var timers = _server && _allowDrop ? _timers.Intersect(ServerTimers(false)) : _timers;
            foreach (var timer in timers) timer.Start();
            return result;
        }

        private int PlayerCount() => _server ? Server().Players.Count : 0;

        // The host's own client is also a server client; it stays audible so only the others go silent.
        private List<Timer> ServerTimers(bool requirePlayers = true)
        {
            var netServer = Field(Field(Game(), "ServerManager"), "_netServer");
            var lookup = netServer.GetType().GetMethod("GetUpdateManagerForClient", Instance)
                         ?? throw new ScenarioException("HKMP's server has no GetUpdateManagerForClient.");
            var others = Server().Players.Where(player => player.Username != _host && (_target == null || player.Username == _target)).ToList();
            if (requirePlayers && others.Count == 0) throw new ScenarioException("No other player is connected to silence.");
            return others.Select(player => SendTimer(lookup.Invoke(netServer, new object[] { player.Id }))).ToList();
        }

        private static IServerManager Server() => (IServerManager)Field(Game(), "ServerManager");

        private static object Game() => Field(ModHooks.GetMod("HKMP") ?? throw new ScenarioException("HKMP is not loaded."), "_gameManager");

        private static Timer SendTimer(object owner, string property) =>
            SendTimer(owner.GetType().GetProperty(property, Instance)?.GetValue(owner, null)
                      ?? throw new ScenarioException($"HKMP has no {owner.GetType().Name}.{property}."));

        private static Timer SendTimer(object updateManager)
        {
            for (var type = updateManager.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField("_sendTimer", Instance);
                if (field != null) return (Timer)field.GetValue(updateManager);
            }

            throw new ScenarioException("HKMP's update manager has no send timer.");
        }

        // Private fields of a base class are only visible from that class, so the search walks up the hierarchy.
        private static object Field(object owner, string name)
        {
            for (var type = owner.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(name, Instance);
                if (field != null) return field.GetValue(owner) ?? throw new ScenarioException($"HKMP's {type.Name}.{name} is not set.");
            }

            throw new ScenarioException($"HKMP has no field {owner.GetType().Name}.{name}.");
        }
    }
}
