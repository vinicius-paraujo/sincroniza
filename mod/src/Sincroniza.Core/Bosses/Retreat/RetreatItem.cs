using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Bosses.Retreat
{
    /// <summary>One way out to record: the fight it belongs to and the room where it is walked.</summary>
    public sealed class RetreatItem
    {
        public RetreatItem(string fightId, string scene, IEnumerable<FightStart> starts = null, WaitGateSettings gate = null, bool hasArea = true)
        {
            FightId = fightId;
            HasArea = hasArea || gate != null;
            Scene = scene;
            Gates = gate?.Gates?.ToList() ?? new List<string>();
            Height = gate?.Height ?? -1f;
            Below = gate?.Below ?? WaitArea.Floor;
            Raise = gate?.Raise ?? 0f;
            WidenLeft = gate?.WidenLeft ?? 0f;
            WidenRight = gate?.WidenRight ?? 0f;
            Starts = (starts ?? Enumerable.Empty<FightStart>()).ToList();
            Fork = gate?.Fork ?? false;
            TwoSided = Fork || (gate?.TwoSided ?? false);
            Door = gate?.Door ?? "";
            FalseFields = gate?.FalseFields?.ToList() ?? new List<string>();
            Anchor = gate?.Anchor;
            From = gate?.From ?? "";
        }

        /// <summary>Where the area is set when no gates bound it; null until it is marked, or when gates bound it.</summary>
        public ArenaSpot Anchor { get; set; }

        /// <summary>Whether the area is set from an anchor, because the arena has no gates to measure it from.</summary>
        public bool Anchored => HasArea && Gates.Count == 0;

        /// <summary>The passage of the room before that the knight is brought in through; see <see cref="WaitGateSettings.From"/>.</summary>
        public string From { get; }

        /// <summary>
        /// The arena's single entrance splits into two ways; its left and right ways out are kept for the halves of
        /// the room instead of for the doors.
        /// </summary>
        public bool Fork { get; set; }

        /// <summary>The arena is reached from both sides, so a way out is recorded for each.</summary>
        public bool TwoSided { get; set; }

        /// <summary>
        /// Whether knights wait in an area of this arena. Fights where each player acts on their own, by a hit,
        /// a challenge or the dream nail, have no area and no way out to record; they are only visited.
        /// </summary>
        public bool HasArea { get; }

        /// <summary>The family this fight belongs to, named by its base case; empty when it is in none.</summary>
        public string Family { get; set; } = "";

        /// <summary>Whether this fight is its family's base case.</summary>
        public bool BaseCase { get; set; }

        /// <summary>The ways out this arena needs: the single one, or one for each side, and none without an area.</summary>
        public IReadOnlyList<RetreatSide> Sides => !HasArea ? new RetreatSide[0]
            : TwoSided ? new[] { RetreatSide.Left, RetreatSide.Right } : new[] { RetreatSide.Single };

        public string FightId { get; }
        public string Scene { get; }

        /// <summary>
        /// What begins the fight. A way out is recorded in the room as a player first meets it, with the boss
        /// still alive, so these are held while recording instead of marking the boss defeated, which can
        /// change the room itself.
        /// </summary>
        public IReadOnlyList<FightStart> Starts { get; }

        /// <summary>The door the knight is brought in through; empty when the developer walks there alone.</summary>
        public string Door { get; set; } = "";

        /// <summary>Progress flags cleared before travelling, so the room is as a player first meets it.</summary>
        public List<string> FalseFields { get; set; } = new List<string>();

        /// <summary>Where the knight is put on entering the room, for arenas far from every door; null at the door.</summary>
        public ArenaSpot Arrival { get; set; }

        /// <summary>The battle gates that bound the waiting area.</summary>
        public IReadOnlyList<string> Gates { get; }

        /// <summary>The waiting area's height above the gates' base, as it will be saved; negative for no limit.</summary>
        public float Height { get; private set; }

        /// <summary>How far below the gates' base the waiting area reaches.</summary>
        public float Below { get; }

        public const float HeightStep = 0.5f;

        /// <summary>How far above the gates' base the waiting area starts; see <see cref="WaitGateSettings.Raise"/>.</summary>
        public float Raise { get; set; }

        /// <summary>Moves the area's base by steps, up or down without limit: a lid, a single gate or an anchor can stand well above the floor.</summary>
        public void Lift(int steps) => Raise += steps * HeightStep;

        /// <summary>Where the area's left and right edges stand past the gates; see <see cref="WaitGateSettings.WidenLeft"/>.</summary>
        public float WidenLeft { get; set; }
        public float WidenRight { get; set; }

        /// <summary>Moves the left edge by steps; positive moves it further left, out of the gates.</summary>
        public void SpreadLeft(int steps) => WidenLeft += steps * HeightStep;

        /// <summary>Moves the right edge by steps; positive moves it further right, out of the gates.</summary>
        public void SpreadRight(int steps) => WidenRight += steps * HeightStep;

        /// <summary>Sets the height a saved recording was made with.</summary>
        public void Restore(float height) => Height = height <= 0f ? -1f : height;

        /// <summary>Raises or lowers the area by steps. Lowered to nothing it becomes unlimited, and raised from unlimited it starts at one step.</summary>
        public void Adjust(int steps)
        {
            var height = Height < 0f ? (steps > 0 ? 0f : -1f) : Height;
            height += steps * HeightStep;
            Height = height <= 0f ? -1f : height;
        }
    }
}
