using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol
{
    public sealed class EnemyCoinPacket : ReliablePacket
    {
        public uint Id { get; set; }
        public uint Token { get; set; }
        public string Scene { get; set; }
        public int Value { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float VelocityX { get; set; }
        public float VelocityY { get; set; }
        public bool Local { get; set; }
        public override void WriteData(IPacket packet)
        {
            packet.Write(Id); packet.Write(Token); packet.Write(Scene); packet.Write(Value);
            packet.Write(X); packet.Write(Y); packet.Write(VelocityX); packet.Write(VelocityY); packet.Write(Local);
        }
        public override void ReadData(IPacket packet)
        {
            Id = packet.ReadUInt(); Token = packet.ReadUInt(); Scene = packet.ReadString(); Value = packet.ReadInt();
            X = packet.ReadFloat(); Y = packet.ReadFloat(); VelocityX = packet.ReadFloat(); VelocityY = packet.ReadFloat(); Local = packet.ReadBool();
        }
    }

    public sealed class EnemyCoinIdPacket : ReliablePacket
    {
        public uint Id { get; set; }
        public override void WriteData(IPacket packet) => packet.Write(Id);
        public override void ReadData(IPacket packet) => Id = packet.ReadUInt();
    }
}
