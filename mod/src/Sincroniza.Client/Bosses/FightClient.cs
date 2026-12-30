using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Bosses;
using Sincroniza.Protocol;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Sincroniza.Client.Bosses;

/// <summary>The fights the server announces, at most one per room.</summary>
public sealed class FightClient
{
    private readonly BossCatalog _catalog;
    private readonly IClientAddonNetworkSender<PacketId> _sender;
    private readonly Dictionary<string, FightStatePacket> _states = new Dictionary<string, FightStatePacket>();
    private readonly HashSet<uint> _endReported = new HashSet<uint>();
    private FightStatePacket _latest;

    public FightClient(BossCatalog catalog, IClientAddonNetworkSender<PacketId> sender)
    {
        _catalog = catalog;
        _sender = sender;
    }

    public FightRosters Rosters { get; } = new FightRosters();
    public event Action RosterChanged;

    /// <summary>The fight under way in the room the local knight stands in; null when there is none.</summary>
    public FightStatePacket Here => In(UnitySceneManager.GetActiveScene().name);

    /// <summary>The fight under way in the local room or, without one, the last the server announced anywhere.</summary>
    public FightStatePacket State => Here ?? _latest;

    public BossFight Description => Describe(State);
    public event Action<FightStatePacket> Changed;

    /// <summary>A death the server recorded in a fight under way.</summary>
    public event Action<BossDeathPacket> BossDied;

    public void Register(IClientManager manager, IClientAddonNetworkReceiver<PacketId> receiver)
    {
        receiver.RegisterPacketHandler<FightRosterPacket>(PacketId.FightRoster, packet =>
        {
            if (!_catalog.All.Any(fight => fight.Id == packet.FightId && fight.Scenes.Contains(packet.Scene))) return;
            if (Rosters.Of(packet.Scene).Update(packet.FightId, packet.Scene, packet.Instance, packet.Sequence, packet.InitialCount,
                packet.Active, packet.LocalEligible, packet.Eligible)) RosterChanged?.Invoke();
        });
        receiver.RegisterPacketHandler<BossDeathPacket>(PacketId.BossDeath, packet =>
        {
            if (In(packet.Scene)?.Instance == packet.Instance) BossDied?.Invoke(packet);
        });
        receiver.RegisterPacketHandler<FightStatePacket>(PacketId.FightState, packet =>
        {
            if (Describe(packet) == null) return;
            if (_states.TryGetValue(packet.Scene, out FightStatePacket known) && packet.Sequence <= known.Sequence) return;
            _states[packet.Scene] = packet;
            if (_latest == null || packet.Sequence > _latest.Sequence) _latest = packet;
            Changed?.Invoke(packet);
        });
        manager.DisconnectEvent += () =>
        {
            _states.Clear();
            _endReported.Clear();
            _latest = null;
            Rosters.Clear();
            RosterChanged?.Invoke();
        };
    }

    public BossFight Describe(FightStatePacket state) => _catalog.All.FirstOrDefault(fight => fight.Id == state?.FightId);

    /// <summary>The fight under way in a room; null when there is none.</summary>
    public FightStatePacket In(string scene) =>
        scene != null && _states.TryGetValue(scene, out FightStatePacket state) && state.Active ? state : null;

    public bool ActiveIn(string scene) => In(scene) != null;

    /// <summary>Whether this is the fight under way in the room the local knight stands in.</summary>
    public bool ActiveHere(string fightId) => Here?.FightId == fightId;

    /// <summary>
    /// How many players the enemies of the local room are balanced for: during a fight, those who began it; outside
    /// one, the given number.
    /// </summary>
    public int BalancedPlayers(int outsideFights) =>
        Rosters.In(UnitySceneManager.GetActiveScene().name)?.InitialCount ?? outsideFights;

    /// <summary>Reports the end of the fight in the local room, once.</summary>
    public void ReportEnd()
    {
        FightStatePacket state = Here;
        if (state == null || !_endReported.Add(state.Instance)) return;
        _sender.SendEvent(PacketId.FightEnd, new FightEndPacket { FightId = state.FightId, Instance = state.Instance });
    }
}
