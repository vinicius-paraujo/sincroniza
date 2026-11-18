using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Modding;
using Sincroniza.Debug.Core;
using Sincroniza.Debug.Core.Handover;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Starts moving the scene host role of this copy's room between the players, through the server's own transfer,
    /// the one a silent host triggers. It runs in the background while the rest of the scenario fights; only the copy
    /// that runs the server can do it.
    /// </summary>
    /// <remarks>
    /// With <c>states</c>, the role moves instead when this copy hosts the room and the named machine has held one of
    /// those states for a few frames, long enough for the state to have reached the other player.
    /// </remarks>
    public sealed class ForceHandoverStep : IStep
    {
        private readonly string _folder;
        private readonly HandoverSchedule _schedule;
        private readonly string _object, _fsm;
        private readonly string[] _states;

        public ForceHandoverStep(string folder, int seed, double min, double max, int count, string obj, string fsm, string[] states)
        {
            _folder = folder;
            _schedule = new HandoverSchedule(seed, min, max, count);
            _object = obj; _fsm = fsm; _states = states;
        }

        public string Description => _states.Length == 0
            ? $"move the scene host at random instants in the background, seed {_schedule.Seed}"
            : $"move the scene host when {_object} holds {string.Join(", ", _states)}";

        public void Start()
        {
            HandoverChaos.Stop();
            var chaos = new GameObject("Sincroniza handover chaos").AddComponent<HandoverChaos>();
            UnityEngine.Object.DontDestroyOnLoad(chaos.gameObject);
            chaos.Begin(_folder, _schedule, _object, _fsm, _states);
        }

        public StepResult Poll() => StepResult.Succeeded($"seed {_schedule.Seed}; writing {Path.Combine(_folder, "handovers.jsonl")}");
    }

    /// <summary>Stops the background changes of scene host and reports how many happened.</summary>
    public sealed class StopHandoversStep : IStep
    {
        public string Description => "stop moving the scene host";
        public void Start() { }

        public StepResult Poll()
        {
            var done = HandoverChaos.Stop();
            return StepResult.Succeeded($"{done} changes of scene host");
        }
    }

    internal sealed class HandoverChaos : MonoBehaviour
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const int DwellFrames = 3;
        private const float MinimumGap = 1.5f;
        private static HandoverChaos _current;
        private string _file;
        private HandoverSchedule _schedule;
        private string _object, _fsm;
        private string[] _states;
        private object _server;
        private MethodInfo _transfer;
        private int _heldFrames;
        private string _heldState;
        private float _last = -100f;

        public void Begin(string folder, HandoverSchedule schedule, string obj, string fsm, string[] states)
        {
            Directory.CreateDirectory(folder);
            _file = Path.Combine(folder, "handovers.jsonl");
            _schedule = schedule; _object = obj; _fsm = fsm; _states = states ?? new string[0];
            var game = Field(ModHooks.GetMod("HKMP") ?? throw new ScenarioException("HKMP is not loaded."), "_gameManager");
            _server = Field(game, "ServerManager");
            for (var type = _server.GetType(); type != null && _transfer == null; type = type.BaseType)
            {
                _transfer = type.GetMethod("TransferSceneHost", Instance | BindingFlags.DeclaredOnly);
            }
            if (_transfer == null) throw new ScenarioException("HKMP's server has no TransferSceneHost.");
            if (Players().Count == 0) throw new ScenarioException("Only the copy that runs the server can move the scene host.");
            _schedule.Begin(Time.unscaledTime);
            _current = this;
            Write("start", $"\"seed\":{_schedule.Seed},\"mode\":\"{(_states.Length == 0 ? "random" : "state")}\"");
        }

        public static int Stop()
        {
            if (_current == null) return 0;
            var done = _current._schedule.Done;
            _current.Write("stop", $"\"done\":{done}");
            Destroy(_current.gameObject);
            _current = null;
            return done;
        }

        private void Update()
        {
            if (_schedule.Finished) return;
            try
            {
                if (_states.Length == 0)
                {
                    if (_schedule.Due(Time.unscaledTime) && Move(null)) _schedule.Happened(Time.unscaledTime);
                    return;
                }

                var state = HostedState();
                if (state != null && state == _heldState) _heldFrames++; else { _heldState = state; _heldFrames = state == null ? 0 : 1; }
                if (_heldFrames >= DwellFrames && Time.unscaledTime - _last > MinimumGap && Move(state))
                {
                    _schedule.Happened(Time.unscaledTime);
                    _heldFrames = 0;
                }
            }
            catch (Exception e)
            {
                Write("error", $"\"message\":{Json(e.Message)}");
                Destroy(gameObject);
                _current = null;
            }
        }

        /// <summary>The watched machine's state when this copy runs it and it is one of the targets; otherwise null.</summary>
        private string HostedState()
        {
            var menu = HkmpMenu.Find();
            if (!menu.Connected || !menu.ClientManager.IsSceneHost) return null;
            var fsm = FindObjectsOfType<PlayMakerFSM>().FirstOrDefault(machine =>
                (machine.gameObject.name == _object) && machine.FsmName == _fsm && machine.gameObject.activeInHierarchy);
            var state = fsm == null ? null : fsm.ActiveStateName;
            return _states.Contains(state) ? state : null;
        }

        private bool Move(string state)
        {
            var scene = Game.Scene;
            var players = Players();
            var host = players.FirstOrDefault(player => player.Scene == scene && player.IsHost);
            var others = players.Count(player => player.Scene == scene && !player.IsHost);
            if (host == null || others == 0) return false;
            _transfer.Invoke(_server, new object[] { host.Id, true });
            var to = Players().FirstOrDefault(player => player.Scene == scene && player.IsHost);
            _last = Time.unscaledTime;
            Write("handover", $"\"n\":{_schedule.Done + 1},\"scene\":{Json(scene)},\"from\":{Json(host.Name)},\"to\":{Json(to?.Name)}" +
                (state == null ? "" : $",\"state\":{Json(state)}"));
            return to != null && to.Id != host.Id;
        }

        private sealed class Player
        {
            public ushort Id;
            public string Name, Scene;
            public bool IsHost;
        }

        private System.Collections.Generic.List<Player> Players()
        {
            var list = new System.Collections.Generic.List<Player>();
            foreach (DictionaryEntry entry in (IDictionary)Field(_server, "_playerData"))
            {
                var data = entry.Value;
                var type = data.GetType();
                list.Add(new Player
                {
                    Id = (ushort)entry.Key,
                    Name = (string)type.GetProperty("Username").GetValue(data, null),
                    Scene = (string)type.GetProperty("CurrentScene").GetValue(data, null),
                    IsHost = (bool)type.GetProperty("IsSceneHost").GetValue(data, null),
                });
            }
            return list;
        }

        private void Write(string kind, string fields)
        {
            var line = $"{{\"wall\":\"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)}\",\"t\":{Time.unscaledTime.ToString("0.000", CultureInfo.InvariantCulture)},\"kind\":\"{kind}\",{fields}}}";
            try { File.AppendAllText(_file, line + Environment.NewLine); } catch (Exception) { }
        }

        internal static string Json(string value) => value == null ? "null"
            : "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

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
