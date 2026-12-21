using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Barrier;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using Sincroniza.Server.Session;

namespace Sincroniza.Server.Barrier;

/// <summary>
/// Counts the players waiting at each fight. Once all of them are there it starts a countdown, the same for
/// everyone, and releases the fight when it ends.
/// </summary>
public sealed class BarrierService
{
    private readonly IServerAddonNetworkSender<PacketId> _sender;
    private readonly PlayerCountService _playerCount;
    private readonly ILog _log;
    private readonly WaitingRoom _room;
    private readonly IServerManager _manager;
    private readonly Dictionary<string, string> _scenes = new Dictionary<string, string>();
    private readonly System.Action<float, System.Action> _schedule;
    // Each countdown has its own number, so the timer of a cancelled one cannot finish its successor.
    private readonly Dictionary<string, int> _countdowns = new Dictionary<string, int>();
    public event System.Action<string> FightStarted;

    /// <param name="schedule">Runs an action on the server thread after a delay in seconds.</param>
    public BarrierService(IServerAddonNetworkSender<PacketId> sender, PlayerCountService playerCount, ILog log,
        IServerManager manager, System.Action<float, System.Action> schedule)
    {
        _sender = sender;
        _playerCount = playerCount;
        _log = log;
        _manager = manager;
        _schedule = schedule;
        _room = new WaitingRoom(playerCount.Count);
        _room.Changed += AnnounceStatus;
        _room.CountdownStarted += StartCountdown;
        _room.CountdownCancelled += CancelCountdown;
        _room.FightReady += Release;
    }

    public void Register(IServerAddonNetworkReceiver<PacketId> receiver)
    {
        receiver.RegisterPacketHandler<BarrierUpdatePacket>(PacketId.BarrierUpdate, (playerId, packet) =>
        {
            OnUpdate(playerId, packet);
        });
        _playerCount.PlayerLeft += playerId => _room.Remove(playerId);
        _playerCount.CountChanged += count => _room.SetPlayerCount(count);
        // Leaving a room must withdraw its arrival even when the client has already loaded the next room.
        _manager.PlayerLeaveSceneEvent += player => _room.Remove(player.Id);
    }

    private void OnUpdate(ushort playerId, BarrierUpdatePacket packet)
    {
        IServerPlayer player = _manager.GetPlayer(playerId);
        if (player == null || string.IsNullOrEmpty(player.CurrentScene) || string.IsNullOrEmpty(packet.FightId)) return;
        if (packet.Query)
        {
            if (_scenes.TryGetValue(packet.FightId, out string waitingScene) && waitingScene == player.CurrentScene)
                _sender.SendEvent(PacketId.BarrierStatus, Status(packet.FightId), playerId);
            return;
        }
        if (packet.Waiting)
        {
            if (_room.Waiting(packet.FightId) != 0 && _scenes[packet.FightId] != player.CurrentScene) return;
            _scenes[packet.FightId] = player.CurrentScene;
            if (!_room.Arrive(packet.FightId, playerId, new WaitPoint(packet.X, packet.Y), packet.InsideGates))
                _sender.SendEvent(PacketId.BarrierStatus, Status(packet.FightId), playerId);
        }
        else
        {
            _room.Leave(packet.FightId, playerId);
        }
    }

    private void AnnounceStatus(string fightId)
    {
        int waiting = _room.Waiting(fightId);
        _log.Info($"Fight {fightId}: {waiting} of {_playerCount.Count} waiting.");
        _sender.BroadcastEvent(PacketId.BarrierStatus, Status(fightId));
    }

    private BarrierStatusPacket Status(string fightId)
    {
        WaitPoint? point = _room.PointOf(fightId);
        return new BarrierStatusPacket
        {
            FightId = fightId,
            Waiting = (ushort)_room.Waiting(fightId),
            Required = (ushort)_playerCount.Count,
            Arrived = _room.Players(fightId).ToList(),
            HasPoint = point.HasValue,
            X = point?.X ?? 0f,
            Y = point?.Y ?? 0f,
        };
    }

    private void StartCountdown(string fightId)
    {
        _log.Info($"Fight {fightId}: everyone is here, counting down.");
        _sender.BroadcastEvent(PacketId.BarrierCountdown,
            new BarrierCountdownPacket { FightId = fightId, Seconds = WaitingRoom.CountdownSeconds });
        int number = _countdowns[fightId] = (_countdowns.TryGetValue(fightId, out int previous) ? previous : 0) + 1;
        _schedule(WaitingRoom.CountdownSeconds, () =>
        {
            if (_countdowns[fightId] == number) _room.Finish(fightId);
        });
    }

    private void CancelCountdown(string fightId)
    {
        _log.Info($"Fight {fightId}: the countdown was cancelled.");
        _sender.BroadcastEvent(PacketId.BarrierCountdown, new BarrierCountdownPacket { FightId = fightId, Seconds = 0f });
    }

    private void Release(string fightId)
    {
        FightStarted?.Invoke(fightId);
        // Every player is named, so a game that never starts can be told apart from one the release never reached.
        string players = string.Join(", ", System.Linq.Enumerable.Select(_manager.Players, player => $"{player.Id} in {player.CurrentScene}"));
        _log.Info($"Fight {fightId}: the countdown ended, releasing to {players}.");
        _sender.BroadcastEvent(PacketId.BarrierRelease, new BarrierReleasePacket { FightId = fightId });
    }
}
