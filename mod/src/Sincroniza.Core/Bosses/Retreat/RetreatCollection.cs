using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Bosses.Retreat
{
    /// <summary>
    /// The ways out still to record, walked one after another. Finishing a recording keeps it and moves on;
    /// a recording that went wrong is started over, and the one before can be taken again, so a single bad
    /// attempt never forces the whole collection to be repeated.
    /// </summary>
    public sealed class RetreatCollection
    {
        private readonly List<RetreatItem> _items;
        private readonly Dictionary<string, List<RetreatPoint>> _recorded = new Dictionary<string, List<RetreatPoint>>();

        public RetreatCollection(IEnumerable<RetreatItem> items)
        {
            _items = items.ToList();
            Move(0);
        }

        /// <summary>
        /// Every fight of the catalog, grouped by family in the families' order with each base case first; fights
        /// in no family come last, in the catalog's order. A fight with no door of its own is entered through the
        /// first door the room is known to have.
        /// </summary>
        public static RetreatCollection For(BossCatalog catalog, IEnumerable<FightFamily> families = null,
            IDictionary<string, List<string>> doors = null)
        {
            var fights = catalog.All.Where(f => f.Scenes.Count > 0).ToList();
            var order = new List<KeyValuePair<BossFight, FightFamily>>();
            foreach (var family in families ?? Enumerable.Empty<FightFamily>())
            {
                var members = family.Members.OrderBy(id => id == family.BaseCase ? 0 : 1).ThenBy(id => id, StringComparer.Ordinal);
                foreach (var id in members)
                {
                    var fight = fights.FirstOrDefault(f => f.Id == id);
                    if (fight != null && order.All(entry => entry.Key != fight)) order.Add(new KeyValuePair<BossFight, FightFamily>(fight, family));
                }
            }
            order.AddRange(fights.Where(f => order.All(entry => entry.Key != f)).Select(f => new KeyValuePair<BossFight, FightFamily>(f, null)));
            var items = order.Select(entry =>
            {
                var fight = entry.Key;
                var item = new RetreatItem(fight.Id, fight.Scenes[0], fight.Starts, fight.WaitGate, fight.AreaArrival)
                {
                    Family = entry.Value?.BaseCase ?? "",
                    BaseCase = entry.Value?.BaseCase == fight.Id,
                };
                if (item.Door.Length == 0 && doors != null && doors.TryGetValue(item.Scene, out var known) && known.Count > 0) item.Door = known[0];
                return item;
            });
            var collection = new RetreatCollection(items);
            collection.Keep(fights.ToDictionary(f => f.Id));
            return collection;
        }

        private void Keep(IDictionary<string, BossFight> fights)
        {
            foreach (var item in _items)
            {
                if (fights[item.FightId].WaitGate == null) continue;
                foreach (var side in new[] { RetreatSide.Single, RetreatSide.Left, RetreatSide.Right })
                {
                    var path = fights[item.FightId].WaitGate.PathOf(side);
                    if (path.Count > 0) _recorded[Key(item.FightId, side)] = path;
                }
            }
            Move(Index);
        }

        /// <summary>
        /// Where a way out is kept: the fight alone for the single one, so recordings made before arenas had two
        /// sides keep their place.
        /// </summary>
        public static string Key(string fightId, RetreatSide side) =>
            side == RetreatSide.Single ? fightId : $"{fightId}/{side.ToString().ToLowerInvariant()}";

        public IReadOnlyList<RetreatItem> Items => _items;

        /// <summary>The side being recorded in the current arena.</summary>
        public RetreatSide Side { get; private set; } = RetreatSide.Single;

        /// <summary>The way out kept for an arena and side, or null.</summary>
        public List<RetreatPoint> KeptFor(RetreatItem item, RetreatSide side) =>
            _recorded.TryGetValue(Key(item.FightId, side), out var points) ? points : null;

        /// <summary>The whole of what the editor holds for an arena, as it is saved.</summary>
        public ArenaRecord Snapshot(RetreatItem item)
        {
            List<RetreatPoint> Side(RetreatSide side) => item.Sides.Contains(side) ? KeptFor(item, side) : null;
            return new ArenaRecord
            {
                FightId = item.FightId,
                Mode = item.Fork ? ArenaRecord.ForkMode : item.TwoSided ? ArenaRecord.TwoSidedMode : ArenaRecord.SingleMode,
                Height = item.Height,
                Raise = item.Raise,
                WidenLeft = item.WidenLeft,
                WidenRight = item.WidenRight,
                Path = Side(RetreatSide.Single),
                LeftPath = Side(RetreatSide.Left),
                RightPath = Side(RetreatSide.Right),
                Arrival = item.Arrival,
                Anchor = item.Anchor,
            };
        }

        /// <summary>
        /// Replaces everything held for an arena with a saved record, so the editor opens exactly as it was left;
        /// nothing from the fight's own data is mixed into what the record says.
        /// </summary>
        public void Load(ArenaRecord record)
        {
            var item = record == null ? null : Find(record.FightId);
            if (item == null || !item.HasArea) return;
            foreach (var side in new[] { RetreatSide.Single, RetreatSide.Left, RetreatSide.Right }) _recorded.Remove(Key(item.FightId, side));
            item.Fork = record.Mode == ArenaRecord.ForkMode;
            item.TwoSided = item.Fork || record.Mode == ArenaRecord.TwoSidedMode;
            void Put(RetreatSide side, List<RetreatPoint> points)
            {
                if (item.Sides.Contains(side) && points != null && points.Count > 0) _recorded[Key(item.FightId, side)] = points;
            }
            Put(RetreatSide.Single, record.Path);
            Put(RetreatSide.Left, record.LeftPath);
            Put(RetreatSide.Right, record.RightPath);
            item.Restore(record.Height);
            item.Raise = record.Raise;
            item.WidenLeft = record.WidenLeft;
            item.WidenRight = record.WidenRight;
            item.Arrival = record.Arrival;
            if (record.Anchor != null) item.Anchor = record.Anchor;
            if (Current == item && Recording == null) Move(Index);
        }

        /// <summary>Picks which of the current arena's ways out is recorded next, dropping the attempt under way.</summary>
        public void Choose(RetreatSide side)
        {
            if (Current == null || !Current.Sides.Contains(side)) return;
            Recording = null;
            Side = side;
        }

        /// <summary>
        /// Gives the current arena one way out or one for each side. The other kind's recordings are dropped, since
        /// a fight plays either the single way out or the two sides, never both.
        /// </summary>
        public void SetTwoSided(bool twoSided) => SetKind(twoSided, false);

        /// <summary>Gives the current arena a way out for each half of the room; see <see cref="RetreatItem.Fork"/>.</summary>
        public void SetFork() => SetKind(true, true);

        private void SetKind(bool twoSided, bool fork)
        {
            var item = Current;
            if (item == null || !item.HasArea || (item.TwoSided == twoSided && item.Fork == fork)) return;
            Recording = null;
            foreach (var side in item.Sides) _recorded.Remove(Key(item.FightId, side));
            item.TwoSided = twoSided;
            item.Fork = fork;
            Side = item.Sides[0];
        }

        public int Index { get; private set; }
        public int Count => _items.Count;
        public bool Done => Index >= _items.Count;
        public RetreatItem Current => Done ? null : _items[Index];

        /// <summary>The arena of the given fight, or null when the catalog has no such fight.</summary>
        public RetreatItem Find(string fightId) => _items.FirstOrDefault(item => item.FightId == fightId);

        /// <summary>The recording under way, or null while the knight is being placed.</summary>
        public RetreatRecording Recording { get; private set; }

        public IReadOnlyDictionary<string, List<RetreatPoint>> Recorded => _recorded;

        /// <summary>Starts recording the current way out where the knight stands.</summary>
        public void Begin()
        {
            if (!Done && Current.HasArea) Recording = new RetreatRecording();
        }

        /// <summary>
        /// Keeps the recording, ended where the knight stands. The collection stays on this way out, so it can be
        /// watched before moving on.
        /// </summary>
        public List<RetreatPoint> Finish(float x, float y, bool grounded)
        {
            if (Recording == null) throw new InvalidOperationException("Nothing is being recorded.");
            Recording.Finish(x, y, grounded);
            var points = Recording.Points;
            _recorded[Key(Current.FightId, Side)] = points;
            Recording = null;
            return points;
        }

        /// <summary>The way out kept for the current fight, or null while it has none.</summary>
        public List<RetreatPoint> Kept => Current == null ? null : KeptFor(Current, Side);

        /// <summary>Moves on to the next way out once the current one is kept, or at once from a fight without an area.</summary>
        public void Next()
        {
            if (Kept != null || (Current != null && !Current.HasArea)) Move(Index + 1);
        }

        /// <summary>Drops the recording under way, or the one kept, so this way out is taken again.</summary>
        public void Restart()
        {
            Recording = null;
            if (Current != null) _recorded.Remove(Key(Current.FightId, Side));
        }

        /// <summary>Goes straight to a way out, as another copy of the game collecting the same arenas did.</summary>
        public void Seek(int index)
        {
            Recording = null;
            Move(Math.Max(0, Math.Min(index, _items.Count)));
        }

        /// <summary>Drops the recording under way and returns to the way out before, to take it again.</summary>
        public void Back()
        {
            Recording = null;
            if (Index > 0) Move(Index - 1);
        }

        // Each arena opens on its first way out still missing, or on its first when all are kept.
        private void Move(int index)
        {
            Index = index;
            var item = Current;
            if (item == null) return;
            if (!item.HasArea)
            {
                Side = RetreatSide.Single;
                return;
            }
            Side = item.Sides.FirstOrDefault(side => KeptFor(item, side) == null);
            if (!item.Sides.Contains(Side)) Side = item.Sides[0];
        }
    }
}
