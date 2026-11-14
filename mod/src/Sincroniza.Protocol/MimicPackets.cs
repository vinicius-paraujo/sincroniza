using System.Collections.Generic;
using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol {
    /// <summary>
    /// A client entered a room with mimics and asks which player each one poses as. Asking also tells the server
    /// that this client knows the mimic packets, so it only sends them to clients that do.
    /// </summary>
    public sealed class MimicRequestPacket : IPacketData {
        public string Scene { get; set; } = "";
        public List<string> Objects { get; set; } = new List<string>();

        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(Scene);
            packet.Write((byte) Objects.Count);
            foreach (var name in Objects) packet.Write(name);
        }

        public void ReadData(IPacket packet) {
            Scene = packet.ReadString();
            var count = packet.ReadByte();
            Objects = new List<string>(count);
            for (var i = 0; i < count; i++) Objects.Add(packet.ReadString());
        }
    }

    /// <summary>The player a mimic poses as, with the name and the look it shows; drawn by the server.</summary>
    public sealed class MimicAssignPacket : IPacketData {
        public string Scene { get; set; } = "";
        public string Object { get; set; } = "";
        public ushort Player { get; set; }
        public string Name { get; set; } = "";
        public byte Visual { get; set; }

        public bool IsReliable => true;
        // Several mimics of a room are answered in one tick; each must arrive.
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(Scene); packet.Write(Object); packet.Write(Player); packet.Write(Name); packet.Write(Visual);
        }

        public void ReadData(IPacket packet) {
            Scene = packet.ReadString(); Object = packet.ReadString(); Player = packet.ReadUShort();
            Name = packet.ReadString(); Visual = packet.ReadByte();
        }
    }

    /// <summary>
    /// A mimic was set off in one game; the server passes it on so everyone in the room sees it go at once.
    /// </summary>
    public sealed class MimicAppearPacket : IPacketData {
        /// <summary>The player whose knight set it off; set by the server.</summary>
        public ushort Player { get; set; }
        public string Scene { get; set; } = "";
        public string Object { get; set; } = "";
        /// <summary>The state of the mimic's own machine that its trigger leads to.</summary>
        public string State { get; set; } = "";

        public bool IsReliable => true;
        public bool DropReliableDataIfNewerExists => false;

        public void WriteData(IPacket packet) {
            packet.Write(Player); packet.Write(Scene); packet.Write(Object); packet.Write(State);
        }

        public void ReadData(IPacket packet) {
            Player = packet.ReadUShort(); Scene = packet.ReadString(); Object = packet.ReadString(); State = packet.ReadString();
        }
    }
}
