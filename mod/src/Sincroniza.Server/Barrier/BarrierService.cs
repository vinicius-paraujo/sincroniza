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
/// Counts the players waiting at each fight. A fight waits for everyone connected or, when the host balances fights
/// by room, only for the players in its room. Once all of them are there it starts a countdown, the same for everyone,
/// and releases the fight when it ends.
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

    /// <summary>Raised with the fight id and its room when the wait ends.</summary>
    public event System.Action<string, string> FightStarted;

    /// <param name="schedule">Runs an action on the server thread after a delay in seconds.</param>
    public BarrierService(IServerAddonNetworkSender<PacketId> sender, PlayerCountService playerCount, ILog log,
        IServerManager manager, System.Action<float, System.Action> schedule)
    {
        _sender = sender;
        _playerCount = playerCount;
        _log = log;
        _manager = manager;
        _schedule = schedule;
        _room = new WaitingRoom(Required);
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
        _playerCount.CountChanged += _ => _room.Recount();
        // Leaving a room must withdraw its arrival even when the client has already loaded the next room.
        _manager.PlayerLeaveSceneEvent += ChangedRoom;
        // The arrival in a room can be reported before the departure from the previous one.
        _manager.PlayerEnterSceneEvent += ChangedRoom;
    }

    private void ChangedRoom(IServerPlayer player)
    {
        foreach (string fightId in _scenes.Where(wait => wait.Value != player.CurrentScene).Select(wait => wait.Key).ToList())
            _room.Leave(fightId, player.Id);
        _room.Recount();
    }

    private int Required(string fightId) => _manager.ServerSettings.BalanceFightsByRoom
        ? _manager.Players.Count(player => player.CurrentScene == _scenes[fightId])
        : _playerCount.Count;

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
        _log.Info($"Fight {fightId}: {waiting} of {Required(fightId)} waiting.");
        Broadcast(PacketId.BarrierStatus, fightId, Status(fightId));
    }

    private BarrierStatusPacket Status(string fightId)
    {
        WaitPoint? point = _room.PointOf(fightId);
        return new BarrierStatusPacket
        {
            FightId = fightId,
            Waiting = (ushort)_room.Waiting(fightId),
            Required = (ushort)Required(fightId),
            Arrived = _room.Players(fightId).ToList(),
            HasPoint = point.HasValue,
            X = point?.X ?? 0f,
            Y = point?.Y ?? 0f,
        };
    }

    private void StartCountdown(string fightId)
    {
        _log.Info($"Fight {fightId}: everyone is here, counting down.");
        Broadcast(PacketId.BarrierCountdown, fightId,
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
        Broadcast(PacketId.BarrierCountdown, fightId, new BarrierCountdownPacket { FightId = fightId, Seconds = 0f });
    }

    private void Release(string fightId)
    {
        FightStarted?.Invoke(fightId, _scenes[fightId]);
        // Every player is named, so a game that never starts can be told apart from one the release never reached.
        string players = string.Join(", ", System.Linq.Enumerable.Select(_manager.Players, player => $"{player.Id} in {player.CurrentScene}"));
        _log.Info($"Fight {fightId}: the countdown ended, releasing to {players}.");
        Broadcast(PacketId.BarrierRelease, fightId, new BarrierReleasePacket { FightId = fightId });
    }

    private void Broadcast<T>(PacketId id, string fightId, T packet) where T : ReliablePacket, new()
    {
        try
        {
            _sender.BroadcastEvent(id, packet);
        }
        catch (System.InvalidOperationException)
        {
            // While the server stops, HKMP still reports departures but can no longer send. The exception would leave
            // the remaining waits as they were for the next session.
            _log.Info($"Fight {fightId}: the wait was not announced, the server is stopping.");
        }
    }
}
