using Hkmp.Networking.Packet;
using Sincroniza.Core.Currency;

namespace Sincroniza.Protocol {
    public sealed class WalletHelloPacket : IPacketData {
        public int Geo { get; set; }
        public int Essence { get; set; }
        public int SpentEssence { get; set; }
        public int Bank { get; set; }
        // Survives reconnection, so the server can recognise requests it already applied before a drop.
        public ulong Identity { get; set; }
        // The last request the client no longer waits for; a server meeting this identity first continues from it.
        public uint Completed { get; set; }
        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;
        public void WriteData(IPacket packet) { packet.Write(Geo); packet.Write(Essence); packet.Write(SpentEssence); packet.Write(Bank); packet.Write(Identity); packet.Write(Completed); }
        public void ReadData(IPacket packet) { Geo = packet.ReadInt(); Essence = packet.ReadInt(); SpentEssence = packet.ReadInt(); Bank = packet.ReadInt(); Identity = packet.ReadULong(); Completed = packet.ReadUInt(); }
    }

    public sealed class WalletRequestPacket : IPacketData {
        public uint Sequence { get; set; }
        public WalletOperation Operation { get; set; }
        public CurrencyKind Currency { get; set; }
        public int Amount { get; set; }
        public bool IsReliable => true;
        // Every pickup and purchase matters, including two operations made in the same frame.
        public bool DropReliableDataIfNewerExists => false;
        public void WriteData(IPacket packet) { packet.Write(Sequence); packet.Write((byte) Operation); packet.Write((byte) Currency); packet.Write(Amount); }
        public void ReadData(IPacket packet) { Sequence = packet.ReadUInt(); Operation = (WalletOperation) packet.ReadByte(); Currency = (CurrencyKind) packet.ReadByte(); Amount = packet.ReadInt(); }
    }

    public sealed class WalletStatePacket : IPacketData {
        public uint Revision { get; set; }
        public uint Acknowledged { get; set; }
        public bool Accepted { get; set; }
        public int Result { get; set; }
        public int Geo { get; set; }
        public int Essence { get; set; }
        public int SpentEssence { get; set; }
        public int Bank { get; set; }
        public bool IsReliable => true;
        // An earlier receipt can release a native purchase even if another player's balance arrived first.
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(Revision); packet.Write(Acknowledged); packet.Write(Accepted); packet.Write(Result);
            packet.Write(Geo); packet.Write(Essence); packet.Write(SpentEssence); packet.Write(Bank);
        }

        public void ReadData(IPacket packet) {
            Revision = packet.ReadUInt(); Acknowledged = packet.ReadUInt(); Accepted = packet.ReadBool(); Result = packet.ReadInt();
            Geo = packet.ReadInt(); Essence = packet.ReadInt(); SpentEssence = packet.ReadInt(); Bank = packet.ReadInt();
        }
    }
}
