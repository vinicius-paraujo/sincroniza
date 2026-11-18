using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Bosses.Retreat;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses.Retreat
{
    public class RetreatCollectionTests
    {
        private static RetreatCollection Two() =>
            new RetreatCollection(new[] { new RetreatItem("a", "Room_A"), new RetreatItem("b", "Room_B") });

        private static void Walk(RetreatCollection collection, float to)
        {
            collection.Begin();
            collection.Recording.Sample(new RetreatSample { X = 0f, Grounded = true });
            collection.Recording.Sample(new RetreatSample { X = to, Grounded = true });
        }

        [Fact]
        public void Finishing_a_recording_keeps_it_on_the_same_way_out_until_moving_on()
        {
            var collection = Two();
            collection.Next();
            Assert.Equal("a", collection.Current.FightId);
            Walk(collection, 1f);
            collection.Finish(1f, 0f, true);
            Assert.Equal("a", collection.Current.FightId);
            Assert.Equal(1f, collection.Kept[1].X);
            collection.Next();
            Assert.Equal("b", collection.Current.FightId);
            Assert.Null(collection.Kept);
            Assert.Null(collection.Recording);
            Assert.Equal(1f, collection.Recorded["a"][1].X);
        }

        [Fact]
        public void Fights_are_grouped_by_family_with_the_base_case_first_and_enter_through_a_known_door()
        {
            var catalog = new BossCatalog(new List<BossFight> {
                new BossFight { Id = "loose", Scenes = new List<string> { "Room_L" } },
                new BossFight { Id = "b", Scenes = new List<string> { "Room_B" }, WaitGate = new WaitGateSettings { Door = "right1" } },
                new BossFight { Id = "a", Scenes = new List<string> { "Room_A" }, AreaArrival = true },
                new BossFight { Id = "c", Scenes = new List<string> { "Room_C" } },
            });
            var families = new[] {
                new FightFamily { BaseCase = "c", Members = new List<string> { "a", "c" } },
                new FightFamily { BaseCase = "b", Members = new List<string> { "b" } },
            };
            var doors = new Dictionary<string, List<string>> { ["Room_A"] = new List<string> { "left1" }, ["Room_B"] = new List<string> { "left1" } };
            var collection = RetreatCollection.For(catalog, families, doors);
            Assert.Equal(new[] { "c", "a", "b", "loose" }, collection.Items.Select(item => item.FightId));
            Assert.True(collection.Items[0].BaseCase);
            Assert.Equal("c", collection.Items[1].Family);
            Assert.Equal("", collection.Items[3].Family);
            Assert.Equal("left1", collection.Find("a").Door);
            Assert.Equal("right1", collection.Find("b").Door);
            Assert.True(collection.Find("a").HasArea);
        }

        [Fact]
        public void The_base_can_be_lowered_below_the_gates_without_limit()
        {
            var item = Two().Current;
            item.Lift(-3);
            Assert.Equal(-1.5f, item.Raise);
            item.Lift(-100);
            Assert.Equal(-51.5f, item.Raise);
        }

        [Fact]
        public void A_saved_record_gives_back_exactly_what_the_editor_held()
        {
            var collection = Two();
            collection.SetFork();
            Walk(collection, 1f);
            collection.Finish(1f, 0f, true);
            var item = collection.Current;
            item.Adjust(4);
            item.Lift(-2);
            item.SpreadLeft(-1);
            item.SpreadRight(3);
            item.Arrival = new ArenaSpot { X = 5f, Y = 6f };
            item.Anchor = new ArenaSpot { X = 7f, Y = 8f };
            var saved = collection.Snapshot(item);

            var reopened = Two();
            reopened.Load(saved);
            var back = reopened.Current;
            Assert.True(back.Fork);
            Assert.Equal(2f, back.Height);
            Assert.Equal(-1f, back.Raise);
            Assert.Equal(-0.5f, back.WidenLeft);
            Assert.Equal(1.5f, back.WidenRight);
            Assert.Equal(5f, back.Arrival.X);
            Assert.Equal(7f, back.Anchor.X);
            Assert.Equal(1f, reopened.KeptFor(back, RetreatSide.Left)[1].X);
            Assert.Null(reopened.KeptFor(back, RetreatSide.Right));
            Assert.Equal(RetreatSide.Right, reopened.Side);
        }

        [Fact]
        public void A_saved_record_replaces_what_the_fight_data_held()
        {
            var stored = new List<RetreatPoint> { new RetreatPoint { X = 1f, Grounded = true } };
            var catalog = new BossCatalog(new List<BossFight> {
                new BossFight { Id = "a", Scenes = new List<string> { "Room_A" }, WaitGate = new WaitGateSettings { Path = stored, Height = 3f } },
            });
            var collection = RetreatCollection.For(catalog);
            collection.Load(new ArenaRecord { FightId = "a", Mode = ArenaRecord.TwoSidedMode });
            Assert.True(collection.Current.TwoSided);
            Assert.Empty(collection.Recorded);
            Assert.Equal(-1f, collection.Current.Height);
            collection.Load(new ArenaRecord { FightId = "missing" });
        }

        [Fact]
        public void Starting_over_drops_the_attempt_and_stays_on_the_same_way_out()
        {
            var collection = Two();
            Walk(collection, 1f);
            collection.Restart();
            Assert.Null(collection.Recording);
            Assert.Equal("a", collection.Current.FightId);
            Assert.Empty(collection.Recorded);
        }

        [Fact]
        public void Starting_over_after_keeping_a_way_out_takes_it_again()
        {
            var collection = Two();
            Walk(collection, 1f);
            collection.Finish(1f, 0f, true);
            collection.Restart();
            Assert.Null(collection.Kept);
            collection.Next();
            Assert.Equal("a", collection.Current.FightId);
        }

        [Fact]
        public void Going_back_takes_the_previous_way_out_again_and_the_new_attempt_replaces_it()
        {
            var collection = Two();
            Walk(collection, 1f);
            collection.Finish(1f, 0f, true);
            collection.Next();
            collection.Back();
            Assert.Equal("a", collection.Current.FightId);
            Walk(collection, 2f);
            collection.Finish(2f, 0f, true);
            Assert.Equal(2f, collection.Recorded["a"][1].X);
            collection.Next();
            collection.Back();
            collection.Back();
            Assert.Equal(0, collection.Index);
        }

        [Fact]
        public void Seeking_goes_to_the_way_out_another_copy_is_at_and_drops_the_attempt_under_way()
        {
            var collection = Two();
            Walk(collection, 1f);
            collection.Seek(1);
            Assert.Equal("b", collection.Current.FightId);
            Assert.Null(collection.Recording);
            collection.Seek(5);
            Assert.True(collection.Done);
            collection.Seek(-1);
            Assert.Equal(0, collection.Index);
        }

        [Fact]
        public void The_last_way_out_finished_ends_the_collection()
        {
            var collection = Two();
            Walk(collection, 1f);
            collection.Finish(1f, 0f, true);
            collection.Next();
            Walk(collection, 1f);
            collection.Finish(1f, 0f, true);
            collection.Next();
            Assert.True(collection.Done);
            Assert.Null(collection.Current);
        }

        [Fact]
        public void Every_fight_is_collected_in_its_first_room_and_one_without_an_area_has_no_way_out()
        {
            var catalog = new BossCatalog(new List<BossFight> {
                new BossFight {
                    Id = "gated", Scenes = new List<string> { "Room_A" }, WaitGate = new WaitGateSettings(),
                    Starts = new List<FightStart> { new FightStart { Object = "Battle Scene", Fsm = "Battle Control" } },
                },
                new BossFight { Id = "frozen", Scenes = new List<string> { "Room_B" } },
            });
            var collection = RetreatCollection.For(catalog);
            Assert.Equal(2, collection.Count);
            Assert.Equal("Room_A", collection.Current.Scene);
            Assert.Equal("Battle Scene", collection.Current.Starts[0].Object);
            var frozen = collection.Find("frozen");
            Assert.False(frozen.HasArea);
            Assert.Empty(frozen.Sides);
            collection.Seek(1);
            collection.Begin();
            Assert.Null(collection.Recording);
            collection.Next();
            Assert.True(collection.Done);
        }

        [Fact]
        public void The_area_height_starts_from_the_fight_and_falls_back_to_no_limit_when_lowered_to_nothing()
        {
            var item = new RetreatItem("a", "Room_A", null, new WaitGateSettings { Gates = new List<string> { "L", "R" }, Height = 1f });
            Assert.Equal(new[] { "L", "R" }, item.Gates);
            item.Adjust(1);
            Assert.Equal(1.5f, item.Height);
            item.Adjust(-3);
            Assert.Equal(-1f, item.Height);
            item.Adjust(-1);
            Assert.Equal(-1f, item.Height);
            item.Adjust(1);
            Assert.Equal(0.5f, item.Height);
        }

        [Fact]
        public void Every_fight_with_a_wait_gate_is_collected_with_the_door_and_flags_of_its_own_data()
        {
            var catalog = new BossCatalog(new List<BossFight> {
                new BossFight { Id = "a", Scenes = new List<string> { "Room_A" }, WaitGate = new WaitGateSettings { Door = "left1", FalseFields = new List<string> { "killedA" } } },
                new BossFight { Id = "b", Scenes = new List<string> { "Room_B" }, WaitGate = new WaitGateSettings() },
                new BossFight { Id = "frozen", Scenes = new List<string> { "Room_C" } },
            });
            var collection = RetreatCollection.For(catalog);
            Assert.Equal(3, collection.Count);
            Assert.Equal("a", collection.Current.FightId);
            Assert.Equal("left1", collection.Current.Door);
            Assert.Equal(new[] { "killedA" }, collection.Current.FalseFields);
        }

        [Fact]
        public void A_way_out_stored_with_its_fight_starts_kept_and_can_be_recorded_again()
        {
            var stored = new List<RetreatPoint> { new RetreatPoint { X = 1f, Grounded = true }, new RetreatPoint { X = 5f, Grounded = true } };
            var catalog = new BossCatalog(new List<BossFight> {
                new BossFight { Id = "a", Scenes = new List<string> { "Room_A" }, WaitGate = new WaitGateSettings { Path = stored } },
                new BossFight { Id = "b", Scenes = new List<string> { "Room_B" }, WaitGate = new WaitGateSettings() },
            });
            var collection = RetreatCollection.For(catalog);
            Assert.Same(stored, collection.Kept);
            collection.Restart();
            Assert.Null(collection.Kept);
            collection.Begin();
            collection.Finish(9f, 0f, true);
            collection.Next();
            Assert.Equal("b", collection.Current.FightId);
            Assert.Null(collection.Kept);
        }

        [Fact]
        public void An_arena_reached_from_both_sides_keeps_a_way_out_for_each_side()
        {
            var collection = new RetreatCollection(new[] { new RetreatItem("a", "Room_A") { TwoSided = true } });
            collection.Seek(0);
            Assert.Equal(RetreatSide.Left, collection.Side);
            Walk(collection, 1f);
            collection.Finish(1f, 0f, true);
            collection.Choose(RetreatSide.Right);
            Assert.Null(collection.Kept);
            Walk(collection, 2f);
            collection.Finish(2f, 0f, true);
            Assert.Equal(1f, collection.Recorded["a/left"][1].X);
            Assert.Equal(2f, collection.Recorded["a/right"][1].X);
            Assert.False(collection.Recorded.ContainsKey("a"));
        }

        [Fact]
        public void Switching_an_arena_between_one_and_two_ways_out_drops_the_other_kind()
        {
            var collection = Two();
            Walk(collection, 1f);
            collection.Finish(1f, 0f, true);
            collection.SetTwoSided(true);
            Assert.Empty(collection.Recorded);
            Assert.Equal(RetreatSide.Left, collection.Side);
            collection.Choose(RetreatSide.Single);
            Assert.Equal(RetreatSide.Left, collection.Side);
        }

        [Fact]
        public void A_forked_arena_keeps_a_way_out_for_each_half_and_turning_it_into_two_sides_drops_them()
        {
            var collection = Two();
            collection.SetFork();
            Assert.True(collection.Current.Fork);
            Assert.Equal(new[] { RetreatSide.Left, RetreatSide.Right }, collection.Current.Sides);
            Walk(collection, 1f);
            collection.Finish(1f, 0f, true);
            collection.SetTwoSided(true);
            Assert.False(collection.Current.Fork);
            Assert.Empty(collection.Recorded);
        }

        [Fact]
        public void Moving_to_an_arena_opens_its_first_way_out_still_missing()
        {
            var collection = new RetreatCollection(new[] { new RetreatItem("a", "Room_A"), new RetreatItem("b", "Room_B") { TwoSided = true } });
            collection.Seek(1);
            collection.Choose(RetreatSide.Left);
            Walk(collection, 1f);
            collection.Finish(1f, 0f, true);
            collection.Seek(0);
            collection.Seek(1);
            Assert.Equal(RetreatSide.Right, collection.Side);
        }
    }
}
