using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    /// <summary>
    /// Where a player's knight is along the corridor of a fight: the stretch it stands in, or that it gave up and
    /// sends everyone back to the start.
    /// </summary>
    public sealed class CorridorPassPacket : IPacketData {
        public string FightId { get; set; } = "";
        public string Scene { get; set; } = "";
        /// <summary>How many gates the corridor has, so the server needs no catalogue of its own.</summary>
        public byte Gates { get; set; }
        /// <summary>The stretch, from 0; -1 before the first gate.</summary>
        public sbyte Stretch { get; set; }
        public bool GaveUp { get; set; }

        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(FightId); packet.Write(Scene); packet.Write(Gates); packet.Write((byte) Stretch); packet.Write(GaveUp);
        }

        public void ReadData(IPacket packet) {
            FightId = packet.ReadString(); Scene = packet.ReadString(); Gates = packet.ReadByte();
            Stretch = (sbyte) packet.ReadByte(); GaveUp = packet.ReadBool();
        }
    }

    /// <summary>How many gates of a fight's corridor have shut, and how many times it started over.</summary>
    public sealed class CorridorStatePacket : IPacketData {
        public string FightId { get; set; } = "";
        public string Scene { get; set; } = "";
        public byte Closed { get; set; }
        public uint Round { get; set; }

        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => true;

        public void WriteData(IPacket packet) { packet.Write(FightId); packet.Write(Scene); packet.Write(Closed); packet.Write(Round); }

        public void ReadData(IPacket packet) {
            FightId = packet.ReadString(); Scene = packet.ReadString(); Closed = packet.ReadByte(); Round = packet.ReadUInt();
        }
    }
}
