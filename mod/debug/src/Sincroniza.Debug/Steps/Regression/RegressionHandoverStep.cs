using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Modding;
using Sincroniza.Client.Spectating;
using Sincroniza.Debug.Core;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Moves the scene host role of the fight's room between the players in bursts, in the background, from the moment
/// the fight is active until it ends: five changes a seeded 0.2 to 0.5 s apart, then 4 s without changes so the boss
/// can finish its moves. Each change goes through the server's own transfer, the one a silent host triggers, so only
/// the copy that runs the server can take this step. Every change is written to handovers.txt.
/// </summary>
public sealed class RegressionHandoverStep : IStep
{
    private readonly string _fight, _folder;
    private readonly int _seed;

    public RegressionHandoverStep(string fight, string folder, int seed) { _fight = fight; _folder = folder; _seed = seed; }

    public string Description => $"move the scene host of {_fight} in bursts while it is fought, seed {_seed}";

    public static void StopAll()
    {
        foreach (Mover old in UnityEngine.Object.FindObjectsOfType<Mover>()) UnityEngine.Object.Destroy(old.gameObject);
    }

    public void Start()
    {
        StopAll();
        Mover mover = new GameObject("Sincroniza regression handovers").AddComponent<Mover>();
        UnityEngine.Object.DontDestroyOnLoad(mover.gameObject);
        mover.Begin(_fight, Path.Combine(_folder, "handovers.txt"), _seed);
    }

    public StepResult Poll() => StepResult.Succeeded($"seed {_seed}");

    private sealed class Mover : MonoBehaviour
    {
        private const int BurstSize = 5;
        private const float ShortestGap = 0.2f, LongestGap = 0.5f, Quiet = 4f;
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private string _fight, _file;
        private System.Random _random;
        private object _server;
        private MethodInfo _transfer;
        private bool _active;
        private float _next;
        private int _inBurst, _done;

        public void Begin(string fight, string file, int seed)
        {
            _fight = fight; _file = file; _random = new System.Random(seed);
            object game = Field(ModHooks.GetMod("HKMP") ?? throw new ScenarioException("HKMP is not loaded."), "_gameManager");
            _server = Field(game, "ServerManager");
            for (Type type = _server.GetType(); type != null && _transfer == null; type = type.BaseType)
                _transfer = type.GetMethod("TransferSceneHost", Any | BindingFlags.DeclaredOnly);
            if (_transfer == null) throw new ScenarioException("HKMP's server has no TransferSceneHost.");
            if (((IDictionary)Field(_server, "_playerData")).Count == 0)
                throw new ScenarioException("Only the copy that runs the server can move the scene host.");
            Write($"start\tseed {seed}");
        }

        private void Update()
        {
            FightStatePacket state = FindObjectOfType<SpectatorClient>()?.Fight;
            bool active = state?.FightId == _fight && state.Active;
            if (active && !_active) { _next = Time.unscaledTime + Gap(); _inBurst = 0; }
            if (!active && _active) { Write($"stop\t{_done} changes"); Destroy(gameObject); }
            _active = active;
            if (!active || Time.unscaledTime < _next) return;
            try
            {
                if (Move()) _done++;
            }
            catch (Exception error)
            {
                Write("error\t" + error.Message);
            }
            _inBurst++;
            if (_inBurst < BurstSize) _next = Time.unscaledTime + Gap();
            else { _inBurst = 0; _next = Time.unscaledTime + Quiet; }
        }

        private float Gap() => ShortestGap + (float)_random.NextDouble() * (LongestGap - ShortestGap);

        private bool Move()
        {
            string scene = Game.Scene;
            List<(ushort id, string name, string scene, bool host)> players = Players();
            (ushort id, string name, string scene, bool host) host = players.FirstOrDefault(player => player.scene == scene && player.host);
            if (host.name == null || !players.Any(player => player.scene == scene && !player.host)) return false;
            object silent = Enum.Parse(_transfer.GetParameters()[1].ParameterType, "Silent");
            object netServer = Field(_server, "_netServer");
            object core = netServer.GetType().GetProperty("Core", Any)?.GetValue(netServer, null)
                          ?? throw new ScenarioException("HKMP's server has no core.");
            // The server owns the role on its own thread.
            Action transfer = () => _transfer.Invoke(_server, new object[] { host.id, silent });
            core.GetType().GetMethod("Invoke", Any).Invoke(core, new object[] { transfer });
            (ushort id, string name, string scene, bool host) to = Players().FirstOrDefault(player => player.scene == scene && player.host);
            Write($"handover\t{_done + 1}\tfrom {host.name}\tto {to.name ?? "nobody"}");
            return to.name != null && to.id != host.id;
        }

        private List<(ushort id, string name, string scene, bool host)> Players()
        {
            var list = new List<(ushort id, string name, string scene, bool host)>();
            foreach (DictionaryEntry entry in (IDictionary)Field(_server, "_playerData"))
            {
                Type type = entry.Value.GetType();
                list.Add(((ushort)entry.Key, (string)type.GetProperty("Username").GetValue(entry.Value, null),
                    (string)type.GetProperty("CurrentScene").GetValue(entry.Value, null), (bool)type.GetProperty("IsSceneHost").GetValue(entry.Value, null)));
            }
            return list;
        }

        private void Write(string what)
        {
            try { File.AppendAllText(_file, $"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)}\t{what}{Environment.NewLine}"); }
            catch (Exception) { }
        }

        // Private fields of a base class are only visible from that class, so the search walks up the hierarchy.
        private static object Field(object owner, string name)
        {
            for (Type type = owner.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, Any);
                if (field != null) return field.GetValue(owner) ?? throw new ScenarioException($"HKMP's {type.Name}.{name} is not set.");
            }
            throw new ScenarioException($"HKMP has no field {owner.GetType().Name}.{name}.");
        }
    }
}
