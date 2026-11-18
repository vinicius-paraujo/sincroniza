using System.Collections.Generic;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Bosses.Retreat;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses
{
    public class WaitGateSidesTests
    {
        private static List<RetreatPoint> At(float x) => new List<RetreatPoint> { new RetreatPoint { X = x } };

        [Fact]
        public void A_knight_is_walked_out_on_the_side_it_came_in_from()
        {
            var gate = new WaitGateSettings { LeftPath = At(1f), RightPath = At(2f) };
            Assert.Equal(1f, gate.PathFor(RetreatSide.Left)[0].X);
            Assert.Equal(2f, gate.PathFor(RetreatSide.Right)[0].X);
        }

        [Fact]
        public void A_side_without_a_way_out_falls_back_to_the_single_one_then_to_the_other_side()
        {
            Assert.Equal(3f, new WaitGateSettings { Path = At(3f), LeftPath = At(1f) }.PathFor(RetreatSide.Right)[0].X);
            Assert.Equal(1f, new WaitGateSettings { LeftPath = At(1f) }.PathFor(RetreatSide.Right)[0].X);
            Assert.Null(new WaitGateSettings().PathFor(RetreatSide.Left));
        }

        [Fact]
        public void A_single_standing_gate_begins_a_span_around_it()
        {
            var area = WaitArea.SingleGate(30f, 31f, 20f, 26f, 18f);
            Assert.Equal(30.5f - WaitArea.SingleGateHalfWidth, area.Left);
            Assert.Equal(30.5f + WaitArea.SingleGateHalfWidth, area.Right);
            Assert.Equal(20f, area.Bottom);
        }

        [Fact]
        public void A_single_lid_spans_the_arena_from_the_floor_beneath_it()
        {
            Assert.Equal((28.9f, 33.1f, 22.3f), WaitArea.SingleGate(28.9f, 33.1f, 28f, 28.6f, 22.3f));
            Assert.Equal((28.9f, 33.1f, 28f), WaitArea.SingleGate(28.9f, 33.1f, 28f, 28.6f, null));
        }

        [Fact]
        public void The_side_entered_is_where_the_door_stands_against_the_arena()
        {
            Assert.Equal(RetreatSide.Left, RetreatSides.Entered(10f, 40f));
            Assert.Equal(RetreatSide.Right, RetreatSides.Entered(70f, 40f));
        }

        [Fact]
        public void A_gate_named_with_its_scene_matches_only_the_gate_of_that_scene()
        {
            var listed = new[] { "Room_boss/Battle Gate", "Plain Gate" };
            Assert.True(WaitArea.Names(listed, "Room_boss", "Battle Gate"));
            Assert.False(WaitArea.Names(listed, "Room", "Battle Gate"));
            Assert.True(WaitArea.Names(listed, "Room", "Plain Gate"));
            Assert.True(WaitArea.Names(listed, "Room_boss", "Plain Gate"));
        }
    }
}
