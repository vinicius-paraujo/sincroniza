using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol
{
    /// <summary>
    /// Sent by the server when everyone is waiting at a fight, and again with zero seconds when someone
    /// leaves or joins before it ends. The release that follows the countdown is a separate packet.
    /// </summary>
    public sealed class BarrierCountdownPacket : ReliablePacket
    {
        public string FightId { get; set; } = string.Empty;
        /// <summary>How long until the release; zero cancels the countdown.</summary>
        public float Seconds { get; set; }

        public override void WriteData(IPacket packet)
        {
            packet.Write(FightId);
            packet.Write(Seconds);
        }

        public override void ReadData(IPacket packet)
        {
            FightId = packet.ReadString(PacketLimits.FightId);
            Seconds = packet.ReadFloat();
        }
    }
}
