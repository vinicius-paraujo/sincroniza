using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol
{
    /// <summary>
    /// Sent by the server when every player is waiting: each client releases the fight it was holding.
    /// </summary>
    public sealed class BarrierReleasePacket : ReliablePacket
    {
        public string FightId { get; set; } = string.Empty;

        public override void WriteData(IPacket packet) => packet.Write(FightId);

        public override void ReadData(IPacket packet) => FightId = packet.ReadString(PacketLimits.FightId);
    }
}
