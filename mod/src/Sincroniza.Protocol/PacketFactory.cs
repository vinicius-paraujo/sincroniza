using System;
using Hkmp.Networking.Packet;
using Hkmp.Networking.Packet.Data;

namespace Sincroniza.Protocol
{
    /// <summary>
    /// Creates an empty packet for each identifier, so HKMP can deserialize incoming data.
    /// </summary>
    public static class PacketFactory
    {
        public static IPacketData Create(PacketId id)
        {
            switch (id)
            {
                case PacketId.Hello:
                    return new HelloPacket();
                case PacketId.PlayerCount:
                    return new PlayerCountPacket();
                case PacketId.BarrierUpdate:
                    return new BarrierUpdatePacket();
                case PacketId.BarrierStatus:
                    return new BarrierStatusPacket();
                case PacketId.BarrierRelease:
                    return new BarrierReleasePacket();
                case PacketId.BarrierCountdown:
                    return new BarrierCountdownPacket();
                case PacketId.CombatState:
                    return new CombatStatePacket();
                case PacketId.FightState:
                    return new FightStatePacket();
                case PacketId.FightEnd:
                    return new FightEndPacket();
                case PacketId.BenchRest:
                    return new BenchRestPacket();
                case PacketId.SeatRequest:
                    return new SeatRequestPacket();
                case PacketId.SeatAssigned:
                    return new SeatAssignedPacket();
                case PacketId.SeatRelease:
                    return new SeatReleasePacket();
                case PacketId.WalletHello:
                    return new WalletHelloPacket();
                case PacketId.WalletRequest:
                    return new WalletRequestPacket();
                case PacketId.WalletState:
                    return new WalletStatePacket();
                case PacketId.EnemyCoinSpawn:
                    return new EnemyCoinPacket();
                case PacketId.EnemyCoinCollect:
                case PacketId.EnemyCoinCollected:
                    return new EnemyCoinIdPacket();
                case PacketId.VisualChoice:
                    return new VisualChoicePacket();
                case PacketId.VisualState:
                    return new PacketDataCollection<VisualStatePacket>();
                case PacketId.FightRoster:
                    return new FightRosterPacket();
                case PacketId.FlightReport: return new FlightReportPacket();
                case PacketId.FlightClock: return new FlightClockPacket();
                case PacketId.FlightCapture: return new FlightCapturePacket();
                case PacketId.Helper: return new HelperPacket();
                case PacketId.FalseSpell: return new FalseSpellPacket();
                case PacketId.MimicRequest: return new MimicRequestPacket();
                case PacketId.MimicAssign: return new PacketDataCollection<MimicAssignPacket>();
                case PacketId.MimicAppear: return new PacketDataCollection<MimicAppearPacket>();
                case PacketId.CorridorPass: return new CorridorPassPacket();
                case PacketId.CorridorState: return new CorridorStatePacket();
                default:
                    throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown packet identifier.");
            }
        }
    }
}
