using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Eventing.ServerEvents;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Session;
using Sincroniza.Protocol;
using Sincroniza.Server.Session;

namespace Sincroniza.Server.Bosses;

public sealed class FightService
{
    private readonly IServerManager _manager;
    private readonly IServerAddonNetworkSender<PacketId> _sender;
    private readonly ILog _log;
    private readonly HashSet<ushort> _inArena = new HashSet<ushort>();
    private FightParticipants _participants;
    private FightStatePacket _state;
    private uint _instance;
    private uint _sequence;

    public FightService(IServerManager manager, IServerAddonNetworkSender<PacketId> sender, ILog log)
    {
        _manager = manager; _sender = sender; _log = log;
    }

    public void Register(IServerAddonNetworkReceiver<PacketId> receiver, PlayerCountService players)
    {
        receiver.RegisterPacketHandler<FightEndPacket>(PacketId.FightEnd, (id, packet) =>
        {
            if (_state == null || packet.FightId != _state.FightId || packet.Instance != _state.Instance) return;
            IServerPlayer player = _manager.GetPlayer(id);
            if (player == null || !_participants.CanFight(id) || player.CurrentScene != _state.Scene) return;
            if (_participants.Complete()) Announce();
        });
        _manager.PlayerLeaveSceneEvent += player => LeftArena(player.Id);
        _manager.EntityDeathEvent += BossDied;
        _manager.PlayerEnterSceneEvent += player =>
        {
            if (_state == null) return;
            if (player.CurrentScene == _state.Scene) _inArena.Add(player.Id);
            else LeftArena(player.Id);
            SendTo(player.Id);
        };
        players.PlayerLeft += id =>
        {
            _inArena.Remove(id);
            if (_participants == null) return;
            bool eligible = _participants.CanFight(id);
            bool ended = _participants.Disconnect(id);
            if (eligible || ended) Announce();
        };
    }

    // HKMP's server records each death once, from the player that hosted the room when it happened, so the fight
    // counts its defeated bosses from these rather than from whichever copy happened to run the boss's death.
    private void BossDied(IEntityDeathEvent death)
    {
        if (_state == null || !_state.Active || death.Scene != _state.Scene) return;
        _log.Info($"Fight {_state.FightId} instance {_state.Instance}: {death.EntityName} died.");
        _sender.BroadcastCollectionData(PacketId.BossDeath, new BossDeathPacket
        {
            FightId = _state.FightId,
            Instance = _state.Instance,
            Scene = death.Scene,
            EntityName = death.EntityName,
        });
    }

    private void LeftArena(ushort id)
    {
        if (!_inArena.Remove(id) || _participants?.LeaveArena(id) != true) return;
        _log.Info($"Fight {_state.FightId} instance {_state.Instance}: player {id} withdrew; eligible {_participants.Eligible.Count()}.");
        Announce();
    }

    public void Start(string fightId)
    {
        if (_participants != null && _participants.Abandon())
        {
            _log.Warn($"Fight {_state.FightId} instance {_state.Instance} never reported its end; closing it.");
            Announce();
        }
        IServerPlayer[] players = _manager.Players.ToArray();
        if (players.Length == 0) return;
        _participants = new FightParticipants(players.Select(player => player.Id));
        _state = new FightStatePacket { FightId = fightId, Instance = ++_instance, Scene = players[0].CurrentScene };
        _inArena.Clear();
        foreach (IServerPlayer player in players.Where(player => player.CurrentScene == _state.Scene)) _inArena.Add(player.Id);
        Announce();
    }

    public void Report(ushort id, CombatStatus status)
    {
        if (_participants == null) return;
        bool eligible = _participants.CanFight(id);
        bool ended = _participants.Report(id, status);
        if (ended || eligible != _participants.CanFight(id)) Announce();
    }

    public void SendTo(ushort id)
    {
        if (_state == null) return;
        SendRoster(id);
        _sender.SendSingleData(PacketId.FightState, _state, id);
    }

    private void SendRoster(ushort id)
    {
        _sender.SendSingleData(PacketId.FightRoster, new FightRosterPacket
        {
            FightId = _state.FightId,
            Scene = _state.Scene,
            Instance = _state.Instance,
            Sequence = _state.Sequence,
            Active = _state.Active,
            InitialCount = (ushort)_participants.InitialCount,
            LocalEligible = _participants.CanFight(id),
            Eligible = _participants.Eligible.ToList(),
        }, id);
    }

    private void Announce()
    {
        _state = new FightStatePacket
        {
            FightId = _state.FightId,
            Instance = _state.Instance,
            Scene = _state.Scene,
            Active = _participants.Active,
            Victory = _participants.Victory,
            Sequence = ++_sequence,
        };
        _log.Info($"Fight {_state.FightId} instance {_state.Instance}: active {_state.Active}, victory {_state.Victory}.");
        foreach (IServerPlayer player in _manager.Players) SendRoster(player.Id);
        _sender.BroadcastSingleData(PacketId.FightState, _state);
    }
}
