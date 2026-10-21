using System.Linq;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Session;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Bosses {
    public sealed class FightService {
        private readonly IServerManager _manager;
        private readonly IServerAddonNetworkSender<PacketId> _sender;
        private readonly ILog _log;
        private FightParticipants _participants;
        private FightStatePacket _state;
        private uint _instance;
        private uint _sequence;

        public FightService(IServerManager manager, IServerAddonNetworkSender<PacketId> sender, ILog log) {
            _manager = manager;
            _sender = sender;
            _log = log;
        }

        public void Register(IServerAddonNetworkReceiver<PacketId> receiver) {
            receiver.RegisterPacketHandler<FightEndPacket>(PacketId.FightEnd, (id, packet) => {
                if (_state == null || packet.FightId != _state.FightId || packet.Instance != _state.Instance) return;
                var player = _manager.GetPlayer(id);
                if (player == null || !_participants.Contains(id) || player.CurrentScene != _state.Scene) return;
                if (_participants.Complete()) Announce();
            });
            _manager.PlayerDisconnectEvent += player => {
                if (_participants != null && _participants.Disconnect(player.Id)) Announce();
            };
        }

        public void Start(string fightId) {
            // The barrier only releases with every player waiting, so a fight still active here lost its end signal.
            if (_participants != null && _participants.Abandon()) {
                _log.Warn($"Fight {_state.FightId} instance {_state.Instance} never reported its end; closing it.");
                Announce();
            }

            var players = _manager.Players.ToArray();
            if (players.Length == 0) return;
            _participants = new FightParticipants(players.Select(player => player.Id));
            _state = new FightStatePacket { FightId = fightId, Instance = ++_instance, Scene = players[0].CurrentScene };
            Announce();
        }

        public void Report(ushort id, CombatStatus status) {
            if (_participants != null && _participants.Report(id, status)) Announce();
        }

        public void SendTo(ushort id) {
            if (_state != null) _sender.SendSingleData(PacketId.FightState, _state, id);
        }

        private void Announce() {
            // Each announcement is a new value; queued network packets must not observe later mutations.
            _state = new FightStatePacket {
                FightId = _state.FightId, Instance = _state.Instance, Scene = _state.Scene,
                Active = _participants.Active, Victory = _participants.Victory, Sequence = ++_sequence,
            };
            _log.Info($"Fight {_state.FightId} instance {_state.Instance}: active {_state.Active}, victory {_state.Victory}.");
            _sender.BroadcastSingleData(PacketId.FightState, _state);
        }
    }
}
