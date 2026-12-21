namespace Sincroniza.Protocol;

/// <summary>
/// Longest text each packet field accepts when read. A longer field is rejected by the receiver, so changing a
/// value changes what peers of the same major version accept.
/// </summary>
internal static class PacketLimits
{
    public const int FightId = 64;
    /// <summary>The most player IDs one packet lists.</summary>
    public const int Players = 256;
    public const int Scene = 128;
    // The flight recorder has always read scenes with a shorter limit; raising it would change what it accepts.
    public const int FlightScene = 100;
    /// <summary>A GUID written as text, as the flight recorder names sessions and incidents.</summary>
    public const int Guid = 36;
    public const int Version = 32;
    public const int Bench = 192;
    /// <summary>The name of a game object, as an entity's death names it.</summary>
    public const int EntityName = 128;
}
