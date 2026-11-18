using System.Collections.Generic;

namespace Sincroniza.Core.Visuals
{
    public static class VisualCatalog
    {
        // IDs belong to the network protocol, so installing another visual must never renumber them.
        public const byte Default = 0;
        public const byte Bobao = 1;
        public const byte Patriot = 2;
        public static IReadOnlyList<byte> All { get; } = new byte[] { Default, Bobao, Patriot };
        public static bool Contains(byte id) => id == Default || id == Bobao || id == Patriot;
        public static string Key(byte id) => id == Bobao ? "bobao" : id == Patriot ? "patriot" : "default";
    }
}
