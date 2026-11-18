using System.Collections.Generic;

namespace Sincroniza.Core.Bosses.Retreat
{
    /// <summary>
    /// Everything the arena editor changes in one arena, kept whole in a single file: what is on screen is what is
    /// on disk, and reading the file back gives the editor exactly that again.
    /// </summary>
    public sealed class ArenaRecord
    {
        public string FightId { get; set; }

        /// <summary>"single", "two-sided" or "fork".</summary>
        public string Mode { get; set; } = SingleMode;

        public const string SingleMode = "single", TwoSidedMode = "two-sided", ForkMode = "fork";

        public float Height { get; set; } = -1f;
        public float Raise { get; set; }
        public float WidenLeft { get; set; }
        public float WidenRight { get; set; }

        public List<RetreatPoint> Path { get; set; }
        public List<RetreatPoint> LeftPath { get; set; }
        public List<RetreatPoint> RightPath { get; set; }

        /// <summary>Where the knight is put on entering the room, or null to stay at the door.</summary>
        public ArenaSpot Arrival { get; set; }

        /// <summary>Where the waiting area is set in a room without gates; see <see cref="WaitGateSettings.Anchor"/>.</summary>
        public ArenaSpot Anchor { get; set; }
    }

    public sealed class ArenaSpot
    {
        public float X { get; set; }
        public float Y { get; set; }
    }
}
