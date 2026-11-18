using System.Collections.Generic;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Helper;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Sincroniza.Client.Helper
{
    /// <summary>
    /// Plays every Helper in the room: this player's own, whose journey the way out drives, and those of other
    /// players, drawn from what their games announce. Each change of this player's Helper is announced once.
    /// </summary>
    public sealed class HelperDirector : MonoBehaviour
    {
        private static HelperDirector _instance;

        private IClientAddonNetworkSender<PacketId> _sender;
        private INetClient _network;
        private ILog _log;

        private HelperJourney _journey;
        private HelperView _view;
        private readonly Dictionary<ushort, (HelperReplay Replay, HelperView View)> _others = new Dictionary<ushort, (HelperReplay, HelperView)>();

        public static void Attach(INetClient network, IClientAddonNetworkSender<PacketId> sender, IClientAddonNetworkReceiver<PacketId> receiver, ILog log)
        {
            if (_instance != null) return;
            var obj = new GameObject("Sincroniza Helper Director");
            DontDestroyOnLoad(obj);
            _instance = obj.AddComponent<HelperDirector>();
            _instance._network = network;
            _instance._sender = sender;
            _instance._log = log;
            receiver.RegisterPacketHandler<HelperPacket>(PacketId.Helper, _instance.Received);
            // A Helper belongs to the room it flies in; leaving the room ends this player's and drops the others'.
            UnitySceneManager.activeSceneChanged += (from, to) => _instance.Clear();
        }

        /// <summary>
        /// Starts this player's Helper; the way out reads the journey to know where the knight is and when it may
        /// walk. Without the director, as in a game with only the debug mod, the journey still runs unseen.
        /// </summary>
        public static void Begin(HelperJourney journey)
        {
            if (_instance == null) return;
            _instance._journey = journey;
            if (_instance._view == null) _instance._view = new HelperView();
            _instance.Announce();
        }

        /// <summary>Advances a journey that no director plays, so the way out works the same without one.</summary>
        public static bool Plays => _instance != null;

        private void Update()
        {
            var seconds = Time.deltaTime;
            if (_journey != null)
            {
                _journey.Advance(seconds);
                Announce();
                if (_journey.Stage == HelperStage.Done)
                {
                    _journey = null;
                    _view?.Destroy();
                    _view = null;
                }
                else if (_journey.Visible)
                {
                    _view?.Show(_journey.Pose, seconds);
                }
                else
                {
                    _view?.Hide();
                }
            }
            var gone = new List<ushort>();
            foreach (var pair in _others)
            {
                pair.Value.Replay.Advance(seconds);
                if (!pair.Value.Replay.Visible)
                {
                    gone.Add(pair.Key);
                    continue;
                }
                pair.Value.View.Show(pair.Value.Replay.Pose, seconds);
            }
            foreach (var id in gone)
            {
                _others[id].View.Destroy();
                _others.Remove(id);
            }
        }

        private void Announce()
        {
            var message = _journey?.TakeAnnounced();
            if (message == null || _network == null || !_network.IsConnected) return;
            var m = message.Value;
            _sender.SendSingleData(PacketId.Helper, new HelperPacket
            {
                Scene = UnitySceneManager.GetActiveScene().name,
                Kind = (byte)m.Kind,
                FromX = m.FromX,
                FromY = m.FromY,
                ToX = m.ToX,
                ToY = m.ToY,
                StartX = m.StartX,
                StartY = m.StartY,
            });
        }

        private void Received(HelperPacket packet)
        {
            if (packet.Scene != UnitySceneManager.GetActiveScene().name) return;
            if (!_others.TryGetValue(packet.Player, out var entry))
            {
                entry = (new HelperReplay(), new HelperView());
                _others[packet.Player] = entry;
            }
            entry.Replay.Receive(new HelperMessage
            {
                Kind = (HelperMessageKind)packet.Kind,
                FromX = packet.FromX,
                FromY = packet.FromY,
                ToX = packet.ToX,
                ToY = packet.ToY,
                StartX = packet.StartX,
                StartY = packet.StartY,
            });
            _log?.Info($"Helper of player {packet.Player}: {(HelperMessageKind)packet.Kind} from ({packet.FromX:0.0}, {packet.FromY:0.0}) to ({packet.ToX:0.0}, {packet.ToY:0.0}).");
        }

        private void Clear()
        {
            _journey?.Abandon();
            _journey = null;
            _view?.Destroy();
            _view = null;
            foreach (var entry in _others.Values) entry.View.Destroy();
            _others.Clear();
        }
    }
}
