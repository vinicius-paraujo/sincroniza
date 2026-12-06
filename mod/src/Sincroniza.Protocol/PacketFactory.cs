using System;
using Hkmp.Networking.Packet;
using Hkmp.Networking.Packet.Data;

namespace Sincroniza.Protocol;

/// <summary>
/// Creates an empty packet for each identifier, so HKMP can deserialize incoming data. Every
/// <see cref="ReliablePacket"/> travels in a collection, as <see cref="EventSending"/> sends it.
/// </summary>
public static class PacketFactory
{
    public static IPacketData Create(PacketId id)
    {
        switch (id)
        {
            case PacketId.Hello: return Events<HelloPacket>();
            case PacketId.PlayerCount: return new PlayerCountPacket();
            case PacketId.BarrierUpdate: return Events<BarrierUpdatePacket>();
            case PacketId.BarrierStatus: return Events<BarrierStatusPacket>();
            case PacketId.BarrierRelease: return Events<BarrierReleasePacket>();
            case PacketId.BarrierCountdown: return Events<BarrierCountdownPacket>();
            case PacketId.CombatState: return Events<CombatStatePacket>();
            case PacketId.FightState: return Events<FightStatePacket>();
            case PacketId.FightEnd: return Events<FightEndPacket>();
            case PacketId.FightRoster: return Events<FightRosterPacket>();
            case PacketId.BossDeath: return Events<BossDeathPacket>();
            case PacketId.BenchRest: return Events<BenchRestPacket>();
            case PacketId.SeatRequest: return Events<SeatRequestPacket>();
            case PacketId.SeatAssigned: return Events<SeatAssignedPacket>();
            case PacketId.SeatRelease: return Events<SeatReleasePacket>();
            case PacketId.WalletHello: return Events<WalletHelloPacket>();
            case PacketId.WalletRequest: return Events<WalletRequestPacket>();
            case PacketId.WalletState: return Events<WalletStatePacket>();
            case PacketId.EnemyCoinSpawn: return Events<EnemyCoinPacket>();
            case PacketId.EnemyCoinCollect:
            case PacketId.EnemyCoinCollected: return Events<EnemyCoinIdPacket>();
            case PacketId.VisualChoice: return Events<VisualChoicePacket>();
            case PacketId.VisualState: return Events<VisualStatePacket>();
            case PacketId.VisualStateRequest: return Events<VisualStateRequestPacket>();
            case PacketId.FlightReport: return Events<FlightReportPacket>();
            case PacketId.FlightClock: return new FlightClockPacket();
            case PacketId.FlightCapture: return Events<FlightCapturePacket>();
            case PacketId.Helper: return Events<HelperPacket>();
            case PacketId.FalseSpell: return Events<FalseSpellPacket>();
            case PacketId.SourceRequest:
            case PacketId.SourceTaken: return Events<SourcePacket>();
            case PacketId.SourceReply: return Events<SourceReplyPacket>();
            case PacketId.CounterRequest: return Events<CounterRequestPacket>();
            case PacketId.CounterReply: return Events<CounterReplyPacket>();
            case PacketId.Counters: return Events<CountersPacket>();
            case PacketId.PurchaseRequest: return Events<PurchasePacket>();
            case PacketId.PurchaseReply: return Events<PurchaseReplyPacket>();
            case PacketId.EnemyCoinRest: return Events<EnemyCoinRestPacket>();
            case PacketId.EnemyCoinRefused: return Events<EnemyCoinIdPacket>();
            case PacketId.RewardCount: return Events<RewardCountPacket>();
            default:
                throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown packet identifier.");
        }
    }

    private static IPacketData Events<T>() where T : ReliablePacket, new() => new PacketDataCollection<T>();
}
