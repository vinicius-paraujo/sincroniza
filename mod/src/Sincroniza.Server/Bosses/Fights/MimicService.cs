using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Bosses.Fights;
using Sincroniza.Protocol;
using Sincroniza.Server.Session;
using Sincroniza.Server.Visuals;

namespace Sincroniza.Server.Bosses.Fights
{
    /// <summary>
    /// Draws the player each mimic poses as and passes a mimic set off in one game to the rest of its room, so
    /// every player sees the same knight do the same thing.
    /// </summary>
    public sealed class MimicService
    {
        private readonly IServerManager _manager;
        private readonly IServerAddonNetworkSender<PacketId> _sender;
        private readonly VisualService _visuals;
        private readonly MimicDraw _draw = new MimicDraw(new Random());
        // Only a client that asked for a draw knows these packets; an older one is never sent them.
        private readonly HashSet<ushort> _aware = new HashSet<ushort>();

        public MimicService(IServerManager manager, IServerAddonNetworkSender<PacketId> sender, VisualService visuals)
        {
            _manager = manager; _sender = sender; _visuals = visuals;
        }

        public void Register(IServerAddonNetworkReceiver<PacketId> receiver)
        {
            receiver.RegisterPacketHandler<MimicRequestPacket>(PacketId.MimicRequest, Answer);
            receiver.RegisterPacketHandler<MimicAppearPacket>(PacketId.MimicAppear, Relay);
            _manager.PlayerDisconnectEvent += player =>
            {
                _aware.Remove(player.Id);
                _draw.Forget(player.Id);
            };
        }

        private void Answer(ushort id, MimicRequestPacket packet)
        {
            _aware.Add(id);
            var players = _manager.Players.Select(player => player.Id).ToList();
            foreach (var name in packet.Objects.Distinct())
            {
                var drawn = _draw.For(new MimicSpot { Scene = packet.Scene, Object = name }.Key, players);
                if (drawn == null || !_manager.TryGetPlayer(drawn.Value, out var player)) continue;
                _sender.SendCollectionData(PacketId.MimicAssign, new MimicAssignPacket
                {
                    Scene = packet.Scene,
                    Object = name,
                    Player = player.Id,
                    Name = player.Username,
                    Visual = _visuals.VisualOf(player.Id),
                }, id);
            }
        }

        private void Relay(ushort id, MimicAppearPacket packet)
        {
            packet.Player = id;
            var others = _manager.OthersInRoom(id, packet.Scene).Where(_aware.Contains).ToArray();
            if (others.Length > 0) _sender.SendCollectionData(PacketId.MimicAppear, packet, others);
        }
    }
}
