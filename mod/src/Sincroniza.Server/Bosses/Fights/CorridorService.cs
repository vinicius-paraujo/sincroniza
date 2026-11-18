using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Bosses.Fights;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Bosses.Fights
{
    /// <summary>
    /// Decides for everyone when each gate on the way to a fight shuts: once every connected player stands in the
    /// stretch behind it. It counts players in other rooms too, since the fight waits for them all and a gate shut
    /// before they arrive would keep them out for good. Someone giving up starts the corridor over for everyone.
    /// </summary>
    public sealed class CorridorService
    {
        private readonly IServerManager _manager;
        private readonly IServerAddonNetworkSender<PacketId> _sender;
        private readonly ILog _log;
        // Only a client that reported where it is knows these packets; an older one is never sent them.
        private readonly HashSet<ushort> _aware = new HashSet<ushort>();
        private readonly Dictionary<string, CorridorProgress> _corridors = new Dictionary<string, CorridorProgress>();

        public CorridorService(IServerManager manager, IServerAddonNetworkSender<PacketId> sender, ILog log)
        {
            _manager = manager; _sender = sender; _log = log;
        }

        public void Register(IServerAddonNetworkReceiver<PacketId> receiver)
        {
            receiver.RegisterPacketHandler<CorridorPassPacket>(PacketId.CorridorPass, Reported);
            _manager.PlayerDisconnectEvent += player =>
            {
                _aware.Remove(player.Id);
                foreach (var corridor in _corridors.Values.ToArray()) Advance(corridor, player.Id);
            };
            // An empty room starts afresh: its gates stand open again for whoever comes next.
            _manager.PlayerLeaveSceneEvent += player =>
            {
                foreach (var corridor in _corridors.Values.ToArray())
                    if (!_manager.Players.Any(other => other.Id != player.Id && other.CurrentScene == corridor.Scene))
                        _corridors.Remove(corridor.FightId);
            };
        }

        private void Reported(ushort id, CorridorPassPacket packet)
        {
            _aware.Add(id);
            if (!_corridors.TryGetValue(packet.FightId, out var corridor) || corridor.Scene != packet.Scene)
                _corridors[packet.FightId] = corridor = new CorridorProgress(packet.FightId, packet.Scene, packet.Gates);
            if (packet.GaveUp)
            {
                corridor.StartOver();
                _log.Info($"Fight {corridor.FightId} corridor: player {id} gave up; everyone starts over.");
                Announce(corridor);
                return;
            }
            corridor.Report(id, packet.Stretch);
            if (!Advance(corridor)) Send(corridor, id);
        }

        private bool Advance(CorridorProgress corridor, ushort? leaving = null)
        {
            var everyone = _manager.Players.Select(player => player.Id).Where(id => id != leaving).ToList();
            if (!corridor.Update(everyone)) return false;
            _log.Info($"Fight {corridor.FightId} corridor: everyone is in stretch {corridor.Closed - 1}; gate {corridor.Closed - 1} shuts.");
            Announce(corridor);
            return true;
        }

        private void Announce(CorridorProgress corridor)
        {
            foreach (var id in _aware.ToArray()) Send(corridor, id);
        }

        private void Send(CorridorProgress corridor, ushort id)
        {
            _sender.SendSingleData(PacketId.CorridorState, new CorridorStatePacket
            {
                FightId = corridor.FightId,
                Scene = corridor.Scene,
                Closed = (byte)corridor.Closed,
                Round = corridor.Round,
            }, id);
        }
    }
}
