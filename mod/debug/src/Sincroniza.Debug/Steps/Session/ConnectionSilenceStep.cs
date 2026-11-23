using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Hkmp.Api.Server;
using Modding;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Imitates a tunnel that stalls: stops HKMP's periodic sends for a while and starts them again. Only the
/// send timer stops, so the other side's disconnect timer keeps running exactly as it would during a real
/// stall. On the client this silences the player towards the server; on the host it silences the server
/// towards every other player. The step fails as soon as the session drops. Server state belongs to the server's
/// own thread, so everything the step reads or changes there runs on that thread.
/// </summary>
public sealed class ConnectionSilenceStep : IStep
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private readonly float _seconds;
    private readonly bool _server;
    private readonly string _host;
    private readonly bool _allowDrop;
    private readonly string _target;
    private List<object> _timers;
    private float _since;
    private int _players;
    private float _nextCheck;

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
        if (_server)
        {
            OnServer(() =>
            {
                _timers = ServerTimers();
                _players = Server().Players.Count;
                _timers.ForEach(timer => Call(timer, "Stop"));
            });
        }
        else
        {
            _timers = new List<object> { SendTimer(Field(Game(), "NetClient"), "UpdateManager") };
            _players = 0;
            _timers.ForEach(timer => Call(timer, "Stop"));
        }

        _since = Time.unscaledTime;
    }

    public StepResult Poll()
    {
        if (!_allowDrop && !HkmpMenu.Find().Connected) return Resume(StepResult.Failed($"disconnected after {Elapsed:0.0} s of silence"));
        if (_server && !_allowDrop && PlayerCount() < _players) return Resume(StepResult.Failed($"a player dropped after {Elapsed:0.0} s of silence"));
        if (Elapsed < _seconds)
        {
            SilenceNewConnections();
            return StepResult.Waiting($"silent for {Elapsed:0.0} s");
        }
        return Resume(StepResult.Succeeded($"still connected after {_seconds} s of silence, {_players} players"));
    }

    private float Elapsed => Time.unscaledTime - _since;

    // A player that takes its session back arrives on a new connection, which a real outage silences too; on the
    // server the step silences each connection of its players as it appears.
    private void SilenceNewConnections()
    {
        if (!_server || Time.unscaledTime < _nextCheck) return;
        _nextCheck = Time.unscaledTime + 0.25f;
        OnServer(() =>
        {
            foreach (object timer in ServerTimers(false).Except(_timers).ToList())
            {
                Call(timer, "Stop");
                _timers.Add(timer);
            }
        });
    }

    private StepResult Resume(StepResult result)
    {
        if (!_server)
        {
            _timers.ForEach(timer => Call(timer, "Start"));
            return result;
        }

        OnServer(() =>
        {
            // Reconnection replaces the update manager; restarting its old timer would send on a dead session.
            IEnumerable<object> timers = _allowDrop ? _timers.Intersect(ServerTimers(false)) : _timers;
            foreach (object timer in timers) Call(timer, "Start");
        });
        return result;
    }

    private int PlayerCount()
    {
        int count = 0;
        if (_server) OnServer(() => count = Server().Players.Count);
        return count;
    }

    // The host's own client is also a server client; it stays audible so only the others go silent.
    private List<object> ServerTimers(bool requirePlayers = true)
    {
        object netServer = Field(Field(Game(), "ServerManager"), "_netServer");
        MethodInfo lookup = netServer.GetType().GetMethod("GetUpdateManagerForClient", Instance)
                     ?? throw new ScenarioException("HKMP's server has no GetUpdateManagerForClient.");
        var others = Server().Players.Where(player => player.Username != _host && (_target == null || player.Username == _target)).ToList();
        if (requirePlayers && others.Count == 0) throw new ScenarioException("No other player is connected to silence.");
        return others.Select(player => SendTimer(lookup.Invoke(netServer, new object[] { player.Id }))).ToList();
    }

    private static IServerManager Server() => (IServerManager)Field(Game(), "ServerManager");

    /// <summary>Runs the action on the server's own thread and waits for it.</summary>
    private static void OnServer(Action action)
    {
        object netServer = Field(Field(Game(), "ServerManager"), "_netServer");
        object core = netServer.GetType().GetProperty("Core", Instance)?.GetValue(netServer, null)
                      ?? throw new ScenarioException("HKMP's server has no core.");
        Call(core, "Invoke", action);
    }

    private static void Call(object target, string method, params object[] arguments)
    {
        MethodInfo info = target.GetType().GetMethod(method, Instance)
                          ?? throw new ScenarioException($"HKMP's {target.GetType().Name} has no {method}.");
        try
        {
            info.Invoke(target, arguments);
        }
        catch (TargetInvocationException e) when (e.InnerException != null)
        {
            throw e.InnerException;
        }
    }

    private static object Game() => Field(ModHooks.GetMod("HKMP") ?? throw new ScenarioException("HKMP is not loaded."), "_gameManager");

    private static object SendTimer(object owner, string property) =>
        SendTimer(owner.GetType().GetProperty(property, Instance)?.GetValue(owner, null)
                  ?? throw new ScenarioException($"HKMP has no {owner.GetType().Name}.{property}."));

    private static object SendTimer(object updateManager)
    {
        for (Type type = updateManager.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField("_sendTimer", Instance);
            if (field != null) return field.GetValue(updateManager);
        }

        throw new ScenarioException("HKMP's update manager has no send timer.");
    }

    // Private fields of a base class are only visible from that class, so the search walks up the hierarchy.
    private static object Field(object owner, string name)
    {
        for (Type type = owner.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, Instance);
            if (field != null) return field.GetValue(owner) ?? throw new ScenarioException($"HKMP's {type.Name}.{name} is not set.");
        }

        throw new ScenarioException($"HKMP has no field {owner.GetType().Name}.{name}.");
    }
}
