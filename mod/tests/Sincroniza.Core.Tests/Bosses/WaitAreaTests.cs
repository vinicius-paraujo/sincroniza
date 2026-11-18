using Sincroniza.Core.Bosses;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses
{
    public class WaitAreaTests
    {
        // Gates at x 10 and 40 standing on a floor at height 20.
        private static bool At(float x, float y, float height) => WaitArea.Contains(10f, 40f, 20f, height, x, y);

        [Fact]
        public void Without_a_height_any_point_above_the_floor_between_the_gates_counts()
        {
            Assert.True(At(25f, 20.5f, -1f));
            Assert.True(At(25f, 200f, -1f));
            Assert.False(At(25f, 15f, -1f));
            Assert.False(At(5f, 20.5f, -1f));
        }

        [Fact]
        public void A_height_leaves_out_the_platforms_above_it()
        {
            Assert.True(At(25f, 24f, 5f));
            Assert.False(At(25f, 26f, 5f));
        }

        [Fact]
        public void An_arena_whose_floor_lies_under_the_gates_reaches_down_to_it()
        {
            Assert.False(WaitArea.Contains(10f, 40f, 20f, -1f, 25f, 17.5f));
            Assert.True(WaitArea.Contains(10f, 40f, 20f, -1f, 25f, 17.5f, 3f));
        }

        [Fact]
        public void A_knight_just_below_the_gates_base_still_counts() => Assert.True(At(25f, 19.5f, 5f));
    }
}
