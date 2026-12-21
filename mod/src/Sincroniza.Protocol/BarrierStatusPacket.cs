using System.Collections.Generic;
using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol;

/// <summary>
/// Sent by the server whenever the number of players waiting at a fight changes.
/// </summary>
public sealed class BarrierStatusPacket : ReliablePacket
{
    public string FightId { get; set; } = string.Empty;
    public ushort Waiting { get; set; }
    public ushort Required { get; set; }
    /// <summary>Who is waiting, so each mask of the band is drawn from its player's HUD.</summary>
    public List<ushort> Arrived { get; set; } = new List<ushort>();
    /// <summary>Whether the wait has a point yet; every waiting knight is placed there.</summary>
    public bool HasPoint { get; set; }
    public float X { get; set; }
    public float Y { get; set; }

    public override void WriteData(IPacket packet)
    {
        packet.Write(FightId);
        packet.Write(Waiting);
        packet.Write(Required);
        packet.Write((ushort)Arrived.Count);
        foreach (ushort player in Arrived) packet.Write(player);
        packet.Write(HasPoint);
        packet.Write(X);
        packet.Write(Y);
    }

    public override void ReadData(IPacket packet)
    {
        FightId = packet.ReadString(PacketLimits.FightId);
        Waiting = packet.ReadUShort();
        Required = packet.ReadUShort();
        int arrived = packet.ReadUShort();
        if (arrived > PacketLimits.Players) throw new System.IO.InvalidDataException("Too many waiting players.");
        Arrived = new List<ushort>(arrived);
        for (int i = 0; i < arrived; i++) Arrived.Add(packet.ReadUShort());
        HasPoint = packet.ReadBool();
        X = packet.ReadFloat();
        Y = packet.ReadFloat();
    }
}
