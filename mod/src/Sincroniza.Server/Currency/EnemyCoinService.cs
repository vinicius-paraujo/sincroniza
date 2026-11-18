using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Currency;
using Sincroniza.Protocol;
using Sincroniza.Server.Session;

namespace Sincroniza.Server.Currency
{
    public sealed class EnemyCoinService
    {
        private readonly EnemyCoins _coins = new EnemyCoins();
        private readonly Dictionary<uint, EnemyCoinPacket> _spawns = new Dictionary<uint, EnemyCoinPacket>();
        private readonly Dictionary<ushort, string> _rooms = new Dictionary<ushort, string>();
        private readonly IServerManager _manager;
        private readonly IServerAddonNetworkSender<PacketId> _sender;
        private readonly WalletService _wallet;

        public EnemyCoinService(IServerManager manager, IServerAddonNetworkSender<PacketId> sender, WalletService wallet)
        {
            _manager = manager; _sender = sender; _wallet = wallet;
        }

        public void Register(IServerAddonNetworkReceiver<PacketId> receiver)
        {
            receiver.RegisterPacketHandler<EnemyCoinPacket>(PacketId.EnemyCoinSpawn, Spawn);
            receiver.RegisterPacketHandler<EnemyCoinIdPacket>(PacketId.EnemyCoinCollect, Collect);
            _manager.PlayerEnterSceneEvent += Enter;
            _manager.PlayerLeaveSceneEvent += Leave;
            _manager.PlayerDisconnectEvent += player => { Leave(player); _coins.Disconnect(player.Id); };
            foreach (var player in _manager.Players) _rooms[player.Id] = player.CurrentScene;
        }

        private void Spawn(ushort player, EnemyCoinPacket packet)
        {
            var current = _manager.GetPlayer(player);
            if (!_wallet.Ready || current == null || current.CurrentScene != packet.Scene || packet.Id != 0
                || !Finite(packet.X) || !Finite(packet.Y) || !Finite(packet.VelocityX) || !Finite(packet.VelocityY)) return;
            var coin = _coins.Spawn(player, packet.Token, packet.Scene, packet.Value);
            if (coin == null) return;
            if (!_spawns.TryGetValue(coin.Id, out var saved))
            {
                saved = Copy(packet, coin.Id, false);
                _spawns.Add(coin.Id, saved);
            }
            if (coin.Collected) { AnnounceCollected(coin.Id); return; }
            foreach (var recipient in _manager.InRoom(packet.Scene))
                _sender.SendSingleData(PacketId.EnemyCoinSpawn, Copy(saved, coin.Id, recipient.Id == player), recipient.Id);
        }

        private void Collect(ushort player, EnemyCoinIdPacket packet)
        {
            var current = _manager.GetPlayer(player);
            if (current == null || !_wallet.Ready || !_spawns.TryGetValue(packet.Id, out var coin) || coin.Scene != current.CurrentScene) return;
            var value = _coins.Collect(packet.Id, current.CurrentScene);
            if (value != 0) _wallet.AddEnemyGeo(value);
            AnnounceCollected(packet.Id);
        }

        private void AnnounceCollected(uint id) => _sender.BroadcastSingleData(PacketId.EnemyCoinCollected, new EnemyCoinIdPacket { Id = id });

        private void Enter(IServerPlayer player)
        {
            _rooms[player.Id] = player.CurrentScene;
            foreach (var coin in _spawns.Values.Where(coin => coin.Scene == player.CurrentScene))
            {
                if (_coins.Available(coin.Id)) _sender.SendSingleData(PacketId.EnemyCoinSpawn, Copy(coin, coin.Id, false), player.Id);
            }
        }

        private void Leave(IServerPlayer player)
        {
            if (!_rooms.TryGetValue(player.Id, out var scene)) return;
            _rooms.Remove(player.Id);
            if (_rooms.Values.Contains(scene)) return;
            _coins.LeaveScene(scene);
            foreach (var id in _spawns.Values.Where(coin => coin.Scene == scene).Select(coin => coin.Id).ToArray()) _spawns.Remove(id);
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && System.Math.Abs(value) < 100000;
        private static EnemyCoinPacket Copy(EnemyCoinPacket coin, uint id, bool local) => new EnemyCoinPacket
        {
            Id = id,
            Token = coin.Token,
            Scene = coin.Scene,
            Value = coin.Value,
            X = coin.X,
            Y = coin.Y,
            VelocityX = coin.VelocityX,
            VelocityY = coin.VelocityY,
            Local = local,
        };
    }
}
