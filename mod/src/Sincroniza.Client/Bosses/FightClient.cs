using System;
using System.Linq;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Bosses;
using Sincroniza.Protocol;

namespace Sincroniza.Client.Bosses;

public sealed class FightClient
{
    private readonly BossCatalog _catalog;
    private readonly IClientAddonNetworkSender<PacketId> _sender;
    private uint _sequence;
    private bool _endReported;

    public FightClient(BossCatalog catalog, IClientAddonNetworkSender<PacketId> sender)
    {
        _catalog = catalog;
        _sender = sender;
    }

    public FightRoster Roster { get; } = new FightRoster();
    public event System.Action RosterChanged;

    public FightStatePacket State { get; private set; }
    public BossFight Description => _catalog.All.FirstOrDefault(fight => fight.Id == State?.FightId);
    public event Action<FightStatePacket> Changed;

    /// <summary>A death the server recorded in the fight under way.</summary>
    public event Action<BossDeathPacket> BossDied;

    public void Register(IClientManager manager, IClientAddonNetworkReceiver<PacketId> receiver)
    {
        receiver.RegisterPacketHandler<FightRosterPacket>(PacketId.FightRoster, packet =>
        {
            if (!_catalog.All.Any(fight => fight.Id == packet.FightId && fight.Scenes.Contains(packet.Scene))) return;
            if (Roster.Update(packet.FightId, packet.Scene, packet.Instance, packet.Sequence, packet.InitialCount,
                packet.Active, packet.LocalEligible, packet.Eligible)) RosterChanged?.Invoke();
        });
        receiver.RegisterPacketHandler<BossDeathPacket>(PacketId.BossDeath, packet =>
        {
            if (State == null || packet.FightId != State.FightId || packet.Instance != State.Instance) return;
            BossDied?.Invoke(packet);
        });
        receiver.RegisterPacketHandler<FightStatePacket>(PacketId.FightState, packet =>
        {
            if (packet.Sequence <= _sequence || !_catalog.All.Any(fight => fight.Id == packet.FightId)) return;
            _sequence = packet.Sequence;
            if (State?.Instance != packet.Instance) _endReported = false;
            State = packet;
            Changed?.Invoke(packet);
        });
        manager.DisconnectEvent += () => { State = null; _sequence = 0; _endReported = false; Roster.Clear(); RosterChanged?.Invoke(); };
    }

    public bool ActiveIn(string scene) => State != null && State.Active && State.Scene == scene;

    /// <summary>Whether this is the fight under way in the room the local knight stands in.</summary>
    public bool ActiveHere(string fightId) =>
        State?.FightId == fightId && ActiveIn(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);

    /// <summary>How many players a fight in this room is balanced for: those who began it; outside a fight, everyone connected.</summary>
    public int BalancedPlayers(string scene, int connected) => Roster.InScene(scene) ? Roster.InitialCount : connected;

    public void ReportEnd()
    {
        if (State == null || !State.Active || _endReported) return;
        _endReported = true;
        _sender.SendSingleData(PacketId.FightEnd, new FightEndPacket { FightId = State.FightId, Instance = State.Instance });
    }
}
