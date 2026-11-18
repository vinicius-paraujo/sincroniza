using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Visuals;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Visuals
{
    public sealed class VisualService
    {
        private readonly VisualRoster _roster = new VisualRoster();
        private readonly VisualRoster _reported = new VisualRoster();
        private uint _sequence;
        private readonly IServerAddonNetworkSender<PacketId> _sender;
        public VisualService(IServerAddonNetworkSender<PacketId> sender) => _sender = sender;

        public void Register(IServerManager manager, IServerAddonNetworkReceiver<PacketId> receiver)
        {
            receiver.RegisterPacketHandler<VisualChoicePacket>(PacketId.VisualChoice, (id, packet) =>
            {
                // Only the connection's own appearance can be changed; there is no player ID in the request.
                if (!manager.TryGetPlayer(id, out _) || !_reported.Set(id, packet.Visual, packet.Sequence)) return;
                _roster.Set(id, packet.Visual, ++_sequence);
                _sender.BroadcastCollectionData(PacketId.VisualState, Packet(id, _roster.Players[id]));
            });
            manager.PlayerDisconnectEvent += player => { _roster.Remove(player.Id); _reported.Remove(player.Id); };
        }

        /// <summary>The look a player chose, or the game's own knight when none was announced.</summary>
        public byte VisualOf(ushort player) => _roster.Get(player);

        public void SendTo(ushort player)
        {
            foreach (var choice in _roster.Players)
                // Several players share this packet ID in one tick; single-data sends overwrite each other.
                _sender.SendCollectionData(PacketId.VisualState, Packet(choice.Key, choice.Value), player);
        }

        private static VisualStatePacket Packet(ushort player, VisualState state) => new VisualStatePacket
        {
            Player = player,
            Visual = state.Visual,
            Sequence = state.Sequence,
        };
    }
}
