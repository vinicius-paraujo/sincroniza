using Hkmp.Networking.Packet;

namespace Sincroniza.Protocol;

/// <summary>
/// A death the server recorded during a fight, sent to every player: the fight counts its defeated bosses from these,
/// whichever player hosted the room when each one died.
/// </summary>
/// <remarks>
/// Several deaths can be recorded in one tick, such as Gruz Mother's young, so the packet travels in a collection.
/// </remarks>
public sealed class BossDeathPacket : ReliablePacket
{
    public string FightId { get; set; } = string.Empty;
    public uint Instance { get; set; }
    public string Scene { get; set; } = string.Empty;

    /// <summary>The name of the object that died, such as "Giant Fly".</summary>
    public string EntityName { get; set; } = string.Empty;

    public override void WriteData(IPacket packet)
    {
        packet.Write(FightId);
        packet.Write(Instance);
        packet.Write(Scene);
        packet.Write(EntityName);
    }

    public override void ReadData(IPacket packet)
    {
        FightId = packet.ReadString(PacketLimits.FightId);
        Instance = packet.ReadUInt();
        Scene = packet.ReadString(PacketLimits.Scene);
        EntityName = packet.ReadString(PacketLimits.EntityName);
    }
}
