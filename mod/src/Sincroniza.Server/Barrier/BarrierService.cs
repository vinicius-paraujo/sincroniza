using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Barrier;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using Sincroniza.Server.Session;

namespace Sincroniza.Server.Barrier {
    /// <summary>
    /// Counts the players waiting at each fight and releases the fight for everyone once all of them are there.
    /// </summary>
    public sealed class BarrierService {
        private readonly IServerAddonNetworkSender<PacketId> _sender;
        private readonly PlayerCountService _playerCount;
        private readonly ILog _log;
        private readonly WaitingRoom _room;
        public event System.Action<string> FightStarted;

        public BarrierService(IServerAddonNetworkSender<PacketId> sender, PlayerCountService playerCount, ILog log) {
            _sender = sender;
            _playerCount = playerCount;
            _log = log;
            _room = new WaitingRoom(playerCount.Count);
            _room.Changed += AnnounceStatus;
            _room.FightReady += Release;
        }

        public void Register(IServerAddonNetworkReceiver<PacketId> receiver) {
            receiver.RegisterPacketHandler<BarrierUpdatePacket>(PacketId.BarrierUpdate, OnUpdate);
            _playerCount.PlayerLeft += _room.Remove;
            _playerCount.CountChanged += _room.SetPlayerCount;
        }

        private void OnUpdate(ushort playerId, BarrierUpdatePacket packet) {
            if (packet.Waiting) {
                _room.Arrive(packet.FightId, playerId);
            } else {
                _room.Leave(packet.FightId, playerId);
            }
        }

        private void AnnounceStatus(string fightId) {
            var waiting = _room.Waiting(fightId);
            _log.Info($"Fight {fightId}: {waiting} of {_playerCount.Count} waiting.");
            _sender.BroadcastSingleData(PacketId.BarrierStatus, new BarrierStatusPacket {
                FightId = fightId,
                Waiting = (ushort) waiting,
                Required = (ushort) _playerCount.Count,
            });
        }

        private void Release(string fightId) {
            FightStarted?.Invoke(fightId);
            _log.Info($"Fight {fightId}: everyone is here, releasing.");
            _sender.BroadcastSingleData(PacketId.BarrierRelease, new BarrierReleasePacket { FightId = fightId });
        }
    }
}
