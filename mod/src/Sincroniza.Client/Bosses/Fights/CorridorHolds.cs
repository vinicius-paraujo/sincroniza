using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Client.Networking;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.StateMachines;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Bosses.Fights;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Sincroniza.Client.Bosses.Fights
{
    /// <summary>
    /// The corridor of gates on the way to a fight such as Nosk's. The game shuts each gate behind the first knight
    /// to cross its trigger, and the gates are shared, so a knight ahead would shut the others out. Here the
    /// triggers never shut anything: a wall short of each next gate keeps the group in its stretch, and the server
    /// shuts the gate behind once everyone stands in it. A knight still outside or in the doorway is moved in
    /// first. Someone giving up has everyone carried back to the start, with every gate open.
    /// </summary>
    public sealed class CorridorHolds : MonoBehaviour
    {
        private const string TriggerFsm = "Close";
        private const string TriggerState = "Detect";
        private const string TriggerEvent = "HIT";
        private const string GateVariable = "Gate";
        private const string GateFsm = "BG Control";
        // A knight counts as in a stretch once this far past the gate behind it, clear of the doorway.
        private const float Through = 0.6f;
        // Where a knight caught outside a shutting gate is put, past its far side.
        private const float Inside = 1.5f;
        private const float WallGap = 0.6f;
        private const float WallWidth = 0.6f;
        private const float WallHeight = 30f;
        // How far a knight's middle stands above the floor.
        private const float Feet = 1.3f;

        private readonly List<Gate> _gates = new List<Gate>();
        private BossCatalog _catalog;
        private BarrierClient _barrier;
        private IClientAddonNetworkSender<PacketId> _sender;
        private INetClient _network;
        private ILog _log;
        private BossFight _fight;
        private string _built;
        private int _entries;
        private int _closed;
        private uint _round;
        // The first state heard in the room is taken as it is; only a later new round means someone gave up.
        private bool _heard;
        private int _stretch = int.MinValue;
        // The corridor runs left to right or the other way; read from where the first gate stands against its trigger.
        private float _direction = 1f;

        private sealed class Gate
        {
            public PlayMakerFSM Machine;
            public Rect Area;
            public BoxCollider2D Wall;
        }

        public static void Attach(BossCatalog catalog, BarrierClient barrier, IClientAddonNetworkSender<PacketId> sender,
            IClientAddonNetworkReceiver<PacketId> receiver, INetClient network, ILog log)
        {
            var host = new GameObject("Sincroniza Corridor");
            DontDestroyOnLoad(host);
            var holds = host.AddComponent<CorridorHolds>();
            holds._catalog = catalog; holds._barrier = barrier; holds._sender = sender; holds._network = network; holds._log = log;
            receiver.RegisterPacketHandler<CorridorStatePacket>(PacketId.CorridorState, holds.Changed);
            UnitySceneManager.activeSceneChanged += (_, __) => holds._entries++;
            barrier.GaveUp += holds.GaveUp;
        }

        private void Update()
        {
            var scene = UnitySceneManager.GetActiveScene().name;
            var fight = _catalog.InScene(scene).FirstOrDefault(candidate => candidate.Corridor.Count > 0);
            if (fight == null || !_network.IsConnected) { Clear(); return; }
            var key = $"{fight.Id}#{scene}#{_entries}";
            if (_built != key) Build(key, fight);
            if (_gates.Count != fight.Corridor.Count) return;
            Report();
        }

        private void Build(string key, BossFight fight)
        {
            Clear();
            _built = key;
            _fight = fight;
            foreach (var name in fight.Corridor)
            {
                var trigger = FindObjectsOfType<PlayMakerFSM>().FirstOrDefault(fsm => fsm.FsmName == TriggerFsm && fsm.gameObject.name == name);
                var gate = trigger?.FsmVariables.GetFsmGameObject(GateVariable)?.Value;
                var machine = gate == null ? null : gate.GetComponents<PlayMakerFSM>().FirstOrDefault(fsm => fsm.FsmName == GateFsm);
                // The trigger never shuts its gate itself; the hold keeps it from doing so for good.
                if (machine == null || FsmHold.Install(trigger, TriggerState, TriggerEvent, () => { }) == null)
                {
                    _log.Warn($"Corridor trigger {name} or its gate is missing.");
                    continue;
                }
                if (_gates.Count == 0) _direction = Mathf.Sign(trigger.transform.position.x - gate.transform.position.x);
                _gates.Add(new Gate { Machine = machine, Area = Area(gate) });
            }
            Walls();
            _log.Info($"Corridor of {key}: {_gates.Count} gates held.");
        }

        // A wall short of every gate whose stretch the group may not enter yet.
        private void Walls()
        {
            for (var i = Mathf.Max(1, _closed + 1); i < _gates.Count; i++)
            {
                if (_gates[i].Wall != null) continue;
                var near = _direction > 0f ? _gates[i].Area.xMin : _gates[i].Area.xMax;
                var x = near - _direction * (WallGap + WallWidth / 2f);
                _gates[i].Wall = WaitGate.Block(new Vector2(x, _gates[i].Area.center.y), new Vector2(WallWidth, WallHeight), false);
            }
        }

        // A gate's collider is empty while it stands open, so its area is rebuilt from the collider's corners.
        private static Rect Area(GameObject gate)
        {
            var box = gate.GetComponent<BoxCollider2D>();
            var half = box.size / 2f;
            var a = (Vector2)gate.transform.TransformPoint(box.offset - half);
            var b = (Vector2)gate.transform.TransformPoint(box.offset + half);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private float Far(Gate gate) => _direction > 0f ? gate.Area.xMax : gate.Area.xMin;

        private int StretchOf(float x)
        {
            var stretch = CorridorProgress.Outside;
            for (var i = 0; i < _gates.Count; i++) if ((x - Far(_gates[i])) * _direction >= Through) stretch = i;
            return stretch;
        }

        private void Report()
        {
            var hero = HeroController.instance;
            if (hero == null) return;
            var stretch = StretchOf(hero.transform.position.x);
            if (stretch == _stretch) return;
            _stretch = stretch;
            Send(stretch, false);
        }

        private void Send(int stretch, bool gaveUp)
        {
            _sender.SendSingleData(PacketId.CorridorPass, new CorridorPassPacket
            {
                FightId = _fight.Id,
                Scene = UnitySceneManager.GetActiveScene().name,
                Gates = (byte)_gates.Count,
                Stretch = (sbyte)stretch,
                GaveUp = gaveUp,
            });
        }

        private void GaveUp(string fightId)
        {
            if (_fight == null || fightId != _fight.Id || _gates.Count == 0) return;
            Send(_stretch, true);
        }

        private void Changed(CorridorStatePacket packet)
        {
            if (_fight == null || packet.FightId != _fight.Id || packet.Scene != UnitySceneManager.GetActiveScene().name) return;
            if (!_heard) { _heard = true; _round = packet.Round; }
            else if (packet.Round != _round) StartOver(packet.Round);
            while (_closed < packet.Closed && _closed < _gates.Count) Shut(_closed++);
        }

        private void Shut(int index)
        {
            var gate = _gates[index];
            var hero = HeroController.instance;
            // A knight left outside, or standing in the doorway, would be shut out or caught; it is put inside first.
            if (hero != null && (hero.transform.position.x - Far(gate)) * _direction < Through)
            {
                Place(hero, new Vector2(Far(gate) + _direction * Inside, gate.Area.yMin + Feet));
                _log.Info($"Corridor gate {index}: the knight was not clear of it; moved inside.");
            }
            gate.Machine.SendEvent("BG CLOSE");
            if (index + 1 < _gates.Count && _gates[index + 1].Wall != null)
            {
                Destroy(_gates[index + 1].Wall.gameObject);
                _gates[index + 1].Wall = null;
            }
            _log.Info($"Corridor gate {index} of {_fight.Id}: everyone is behind it; it shuts.");
        }

        private void StartOver(uint round)
        {
            _round = round;
            for (var i = 0; i < _closed && i < _gates.Count; i++) _gates[i].Machine.SendEvent("BG OPEN");
            _closed = 0;
            Walls();
            // Every knight is carried back by its own Helper, as the one who gave up is.
            _barrier.CarryOut(_fight.Id);
            _stretch = int.MinValue;
            _log.Info($"Corridor of {_fight.Id}: someone gave up; everyone is carried back to the start.");
        }

        private static void Place(HeroController hero, Vector2 at)
        {
            hero.transform.position = new Vector3(at.x, at.y, hero.transform.position.z);
            var body = hero.GetComponent<Rigidbody2D>();
            if (body != null) body.velocity = Vector2.zero;
        }

        private void Clear()
        {
            if (_built == null) return;
            foreach (var gate in _gates) if (gate.Wall != null) Destroy(gate.Wall.gameObject);
            _gates.Clear();
            _built = null; _fight = null; _closed = 0; _stretch = int.MinValue; _heard = false;
        }
    }
}
