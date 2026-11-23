using System.Collections.Generic;

namespace Sincroniza.Core.Visuals;

public static class VisualCatalog
{
    // IDs belong to the network protocol, so installing another visual must never renumber them.
    public const byte Default = 0;
    public const byte Bobao = 1;
    public const byte Patriot = 2;
    // Skins from the skin pack carry their own fixed ID from here on; a removed skin keeps its ID reserved.
    public const byte FirstPackId = 3;
    public static IReadOnlyList<byte> Bundled { get; } = new byte[] { Default, Bobao, Patriot };
    public static bool IsBundled(byte id) => id <= Patriot;
    public static string Key(byte id) => id == Bobao ? "bobao" : id == Patriot ? "patriot" : "default";
}
