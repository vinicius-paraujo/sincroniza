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

/// <summary>
/// The fights under way, one per room at most. Each keeps the players who began it, and every client hears of all of
/// them, so a player already knows about a fight when entering its room.
/// </summary>
public sealed class FightService
{
    private readonly IServerManager _manager;
    private readonly IServerAddonNetworkSender<PacketId> _sender;
    private readonly ILog _log;
    // The last fight of each room, by the room's scene; it stays after its end until the room has another.
    private readonly Dictionary<string, Fight> _fights = new Dictionary<string, Fight>();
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
            IServerPlayer player = _manager.GetPlayer(id);
            if (player?.CurrentScene == null || !_fights.TryGetValue(player.CurrentScene, out Fight fight)) return;
            if (packet.FightId != fight.State.FightId || packet.Instance != fight.State.Instance) return;
            if (fight.Participants.CanFight(id) && fight.Participants.Complete()) Announce(fight);
        });
        _manager.PlayerLeaveSceneEvent += ChangedRoom;
        _manager.EntityDeathEvent += BossDied;
        _manager.PlayerEnterSceneEvent += player =>
        {
            ChangedRoom(player);
            if (_fights.TryGetValue(player.CurrentScene, out Fight fight)) SendTo(player.Id, fight);
        };
        players.PlayerLeft += id =>
        {
            foreach (Fight fight in _fights.Values.ToArray())
            {
                fight.InArena.Remove(id);
                bool eligible = fight.Participants.CanFight(id);
                bool ended = fight.Participants.Disconnect(id);
                if (eligible || ended) Announce(fight);
            }
        };
    }

    // HKMP's server records each death once, from the player that hosted the room when it happened, so the fight
    // counts its defeated bosses from these rather than from whichever copy happened to run the boss's death.
    private void BossDied(IEntityDeathEvent death)
    {
        if (!_fights.TryGetValue(death.Scene, out Fight fight) || !fight.State.Active) return;
        _log.Info($"Fight {fight.State.FightId} instance {fight.State.Instance}: {death.EntityName} died.");
        _sender.BroadcastEvent(PacketId.BossDeath, new BossDeathPacket
        {
            FightId = fight.State.FightId,
            Instance = fight.State.Instance,
            Scene = death.Scene,
            EntityName = death.EntityName,
        });
    }

    private void ChangedRoom(IServerPlayer player)
    {
        foreach (Fight fight in _fights.Values.ToArray())
        {
            if (player.CurrentScene == fight.State.Scene) fight.InArena.Add(player.Id);
            else LeftArena(fight, player.Id);
        }
    }

    private void LeftArena(Fight fight, ushort id)
    {
        if (!fight.InArena.Remove(id) || !fight.Participants.LeaveArena(id)) return;
        _log.Info($"Fight {fight.State.FightId} instance {fight.State.Instance}: player {id} withdrew; eligible {fight.Participants.Eligible.Count()}.");
        Announce(fight);
    }

    /// <summary>Begins a fight with the players in its room, whose number stays its balance until it ends.</summary>
    public void Start(string fightId, string scene)
    {
        if (_fights.TryGetValue(scene, out Fight previous) && previous.Participants.Abandon())
        {
            _log.Warn($"Fight {previous.State.FightId} instance {previous.State.Instance} never reported its end; closing it.");
            Announce(previous);
        }
        ushort[] players = _manager.Players.Where(player => player.CurrentScene == scene).Select(player => player.Id).ToArray();
        if (players.Length == 0) return;
        var fight = new Fight(players, new FightStatePacket { FightId = fightId, Instance = ++_instance, Scene = scene });
        _fights[scene] = fight;
        Announce(fight);
    }

    public void Report(ushort id, CombatStatus status)
    {
        foreach (Fight fight in _fights.Values.ToArray())
        {
            bool eligible = fight.Participants.CanFight(id);
            bool ended = fight.Participants.Report(id, status);
            if (ended || eligible != fight.Participants.CanFight(id)) Announce(fight);
        }
    }

    /// <summary>Tells one player about every fight under way, wherever it is.</summary>
    public void SendTo(ushort id)
    {
        foreach (Fight fight in _fights.Values.Where(fight => fight.State.Active)) SendTo(id, fight);
    }

    private void SendTo(ushort id, Fight fight)
    {
        SendRoster(id, fight);
        _sender.SendEvent(PacketId.FightState, fight.State, id);
    }

    private void SendRoster(ushort id, Fight fight)
    {
        _sender.SendEvent(PacketId.FightRoster, new FightRosterPacket
        {
            FightId = fight.State.FightId,
            Scene = fight.State.Scene,
            Instance = fight.State.Instance,
            Sequence = fight.State.Sequence,
            Active = fight.State.Active,
            InitialCount = (ushort)fight.Participants.InitialCount,
            LocalEligible = fight.Participants.CanFight(id),
            Eligible = fight.Participants.Eligible.ToList(),
        }, id);
    }

    private void Announce(Fight fight)
    {
        fight.State = new FightStatePacket
        {
            FightId = fight.State.FightId,
            Instance = fight.State.Instance,
            Scene = fight.State.Scene,
            Active = fight.Participants.Active,
            Victory = fight.Participants.Victory,
            Sequence = ++_sequence,
        };
        _log.Info($"Fight {fight.State.FightId} instance {fight.State.Instance}: active {fight.State.Active}, victory {fight.State.Victory}, balanced for {fight.Participants.InitialCount}.");
        try
        {
            foreach (IServerPlayer player in _manager.Players) SendRoster(player.Id, fight);
            _sender.BroadcastEvent(PacketId.FightState, fight.State);
        }
        catch (System.InvalidOperationException)
        {
            // While the server stops, HKMP still reports departures but can no longer send. The exception would leave
            // the other rooms' fights open for the next session.
            _log.Info($"Fight {fight.State.FightId} instance {fight.State.Instance}: not announced, the server is stopping.");
        }
    }

    private sealed class Fight
    {
        public Fight(ushort[] players, FightStatePacket state)
        {
            Participants = new FightParticipants(players);
            InArena = new HashSet<ushort>(players);
            State = state;
        }

        public FightParticipants Participants { get; }

        public HashSet<ushort> InArena { get; }

        public FightStatePacket State { get; set; }
    }
}
