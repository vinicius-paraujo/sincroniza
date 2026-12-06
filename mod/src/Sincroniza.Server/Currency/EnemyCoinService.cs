using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Currency;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using Sincroniza.Server.Session;

namespace Sincroniza.Server.Currency;

public sealed class EnemyCoinService
{
    private readonly EnemyCoins _coins = new EnemyCoins();
    private readonly RewardClaims _claims = new RewardClaims();
    private readonly Dictionary<uint, EnemyCoinPacket> _spawns = new Dictionary<uint, EnemyCoinPacket>();
    private readonly Dictionary<ushort, string> _rooms = new Dictionary<ushort, string>();
    private readonly IServerManager _manager;
    private readonly IServerAddonNetworkSender<PacketId> _sender;
    private readonly WalletService _wallet;
    private readonly ILog _log;

    public EnemyCoinService(IServerManager manager, IServerAddonNetworkSender<PacketId> sender, WalletService wallet, ILog log)
    {
        _manager = manager; _sender = sender; _wallet = wallet; _log = log;
    }

    public void Register(IServerAddonNetworkReceiver<PacketId> receiver)
    {
        receiver.RegisterPacketHandler<EnemyCoinPacket>(PacketId.EnemyCoinSpawn, Spawn);
        receiver.RegisterPacketHandler<EnemyCoinIdPacket>(PacketId.EnemyCoinCollect, Collect);
        receiver.RegisterPacketHandler<EnemyCoinRestPacket>(PacketId.EnemyCoinRest, Rest);
        _manager.PlayerEnterSceneEvent += Enter;
        _manager.PlayerLeaveSceneEvent += Leave;
        _manager.PlayerDisconnectEvent += player => { Leave(player); _coins.Disconnect(player.Id); _claims.Disconnect(player.Id); };
        foreach (IServerPlayer player in _manager.Players) _rooms[player.Id] = player.CurrentScene;
    }

    private void Spawn(ushort player, EnemyCoinPacket packet)
    {
        IServerPlayer current = _manager.GetPlayer(player);
        if (!_wallet.Ready || current == null || current.CurrentScene != packet.Scene || packet.Id != 0
            || !Finite(packet.X) || !Finite(packet.Y) || !Finite(packet.VelocityX) || !Finite(packet.VelocityY)) return;
        if (packet.Claim != 0 && !Claimed(player, packet)) return;
        EnemyCoin coin = _coins.Spawn(player, packet.Token, packet.Scene, packet.Value);
        if (coin == null) return;
        if (!_spawns.TryGetValue(coin.Id, out EnemyCoinPacket saved))
        {
            saved = Copy(packet, coin.Id, false);
            _spawns.Add(coin.Id, saved);
            _log.Info($"Coin #{coin.Id} worth {coin.Value} announced by player {player} in {coin.Scene}.");
        }
        if (coin.Collected) { AnnounceCollected(coin.Id); return; }
        foreach (IServerPlayer recipient in _manager.InRoom(packet.Scene))
            _sender.SendEvent(PacketId.EnemyCoinSpawn, Copy(saved, coin.Id, recipient.Id == player), recipient.Id);
    }

    // Coins from an object of the world wait for the server to decide whether their reward was already paid elsewhere.
    private bool Claimed(ushort player, EnemyCoinPacket packet)
    {
        RewardDecision decision = _claims.Decide(player, packet.Claim, packet.Scene, packet.Source ?? "", packet.State ?? "", packet.Number);
        if (!decision.Granted)
        {
            _log.Info($"{packet.Source} {packet.State} at {packet.Number} already paid; coin of player {player} refused.");
            _sender.SendEvent(PacketId.EnemyCoinRefused, new EnemyCoinIdPacket { Id = packet.Token }, player);
            return false;
        }
        if (!decision.First || decision.Left < 0) return true;
        _log.Info($"{packet.Source} {packet.State} paid at {decision.Number} to player {player}; {decision.Left} hits left.");
        var count = new RewardCountPacket { Scene = packet.Scene, Source = packet.Source, Left = decision.Left };
        foreach (IServerPlayer recipient in _manager.InRoom(packet.Scene)) _sender.SendEvent(PacketId.RewardCount, count, recipient.Id);
        return true;
    }

    private void Collect(ushort player, EnemyCoinIdPacket packet)
    {
        IServerPlayer current = _manager.GetPlayer(player);
        if (current == null || !_wallet.Ready || !_spawns.TryGetValue(packet.Id, out EnemyCoinPacket coin) || coin.Scene != current.CurrentScene) return;
        int value = _coins.Collect(packet.Id, current.CurrentScene);
        if (value != 0)
        {
            _wallet.AddEnemyGeo(value);
            _log.Info($"Coin #{packet.Id} worth {value} paid to the group, picked up by player {player}.");
        }
        else _log.Info($"Coin #{packet.Id} already paid; pickup by player {player} refused.");
        AnnounceCollected(packet.Id);
    }

    // The resting place replaces the launch, so a player entering the room later finds the coin already there.
    private void Rest(ushort player, EnemyCoinRestPacket packet)
    {
        IServerPlayer current = _manager.GetPlayer(player);
        if (current == null || !Finite(packet.X) || !Finite(packet.Y) || !_spawns.TryGetValue(packet.Id, out EnemyCoinPacket saved)
            || !_coins.MayPlace(packet.Id, player, current.CurrentScene)) return;
        saved.X = packet.X; saved.Y = packet.Y; saved.VelocityX = 0; saved.VelocityY = 0;
        _log.Info($"Coin #{packet.Id} rests at ({packet.X:0.00}, {packet.Y:0.00}).");
        foreach (IServerPlayer recipient in _manager.InRoom(saved.Scene).Where(recipient => recipient.Id != player))
            _sender.SendEvent(PacketId.EnemyCoinRest, packet, recipient.Id);
    }

    private void AnnounceCollected(uint id) => _sender.BroadcastEvent(PacketId.EnemyCoinCollected, new EnemyCoinIdPacket { Id = id });

    private void Enter(IServerPlayer player)
    {
        _rooms[player.Id] = player.CurrentScene;
        foreach (EnemyCoinPacket coin in _spawns.Values.Where(coin => coin.Scene == player.CurrentScene))
        {
            if (_coins.Available(coin.Id)) _sender.SendEvent(PacketId.EnemyCoinSpawn, Copy(coin, coin.Id, false), player.Id);
        }
    }

    private void Leave(IServerPlayer player)
    {
        if (!_rooms.TryGetValue(player.Id, out string scene)) return;
        _rooms.Remove(player.Id);
        if (_rooms.Values.Contains(scene)) return;
        _coins.LeaveScene(scene);
        foreach (uint id in _spawns.Values.Where(coin => coin.Scene == scene).Select(coin => coin.Id).ToArray()) _spawns.Remove(id);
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
        Claim = coin.Claim,
        Source = coin.Source,
        State = coin.State,
        Number = coin.Number,
    };
}
