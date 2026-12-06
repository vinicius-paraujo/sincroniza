using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol;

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
    /// <summary>The reward these coins belong to; zero for an enemy's death, which only one game can cause.</summary>
    public uint Claim { get; set; }
    /// <summary>The object and its machine that paid the reward, such as "Geo Rock 2/Geo Rock".</summary>
    public string Source { get; set; } = "";
    /// <summary>The state of the machine that paid it.</summary>
    public string State { get; set; } = "";
    /// <summary>The object's count of hits left when it paid, or zero for a reward paid once.</summary>
    public int Number { get; set; }
    public override void WriteData(IPacket packet)
    {
        packet.Write(Id); packet.Write(Token); packet.Write(Scene); packet.Write(Value);
        packet.Write(X); packet.Write(Y); packet.Write(VelocityX); packet.Write(VelocityY); packet.Write(Local);
        packet.Write(Claim); packet.Write(Source ?? ""); packet.Write(State ?? ""); packet.Write(Number);
    }
    public override void ReadData(IPacket packet)
    {
        Id = packet.ReadUInt(); Token = packet.ReadUInt(); Scene = packet.ReadString(); Value = packet.ReadInt();
        X = packet.ReadFloat(); Y = packet.ReadFloat(); VelocityX = packet.ReadFloat(); VelocityY = packet.ReadFloat(); Local = packet.ReadBool();
        Claim = packet.ReadUInt(); Source = packet.ReadString(); State = packet.ReadString(); Number = packet.ReadInt();
    }
}

public sealed class EnemyCoinIdPacket : ReliablePacket
{
    public uint Id { get; set; }
    public override void WriteData(IPacket packet) => packet.Write(Id);
    public override void ReadData(IPacket packet) => Id = packet.ReadUInt();
}

/// <summary>Where a coin came to rest in the game that made it, so every game shows it in the same place.</summary>
public sealed class EnemyCoinRestPacket : ReliablePacket
{
    public uint Id { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public override void WriteData(IPacket packet) { packet.Write(Id); packet.Write(X); packet.Write(Y); }
    public override void ReadData(IPacket packet) { Id = packet.ReadUInt(); X = packet.ReadFloat(); Y = packet.ReadFloat(); }
}

/// <summary>How many hits an object has left once the server has counted them, so every game breaks it at the same hit.</summary>
public sealed class RewardCountPacket : ReliablePacket
{
    public string Scene { get; set; } = "";
    public string Source { get; set; } = "";
    public int Left { get; set; }
    public override void WriteData(IPacket packet) { packet.Write(Scene); packet.Write(Source); packet.Write(Left); }
    public override void ReadData(IPacket packet) { Scene = packet.ReadString(); Source = packet.ReadString(); Left = packet.ReadInt(); }
}
