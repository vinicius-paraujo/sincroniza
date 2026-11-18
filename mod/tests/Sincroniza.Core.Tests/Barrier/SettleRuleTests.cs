using Sincroniza.Core.Barrier;
using Xunit;

namespace Sincroniza.Core.Tests.Barrier
{
    public class SettleRuleTests
    {
        [Theory]
        [InlineData(false, false, false, false)]
        [InlineData(true, true, false, false)]
        [InlineData(true, false, true, false)]
        [InlineData(true, false, false, true)]
        public void A_knight_in_motion_is_not_settled(bool ground, bool dash, bool attack, bool recoil) =>
            Assert.False(SettleRule.IsSettled(ground, true, dash, attack, recoil, 0.5f));

        [Fact]
        public void A_grounded_idle_knight_is_settled() => Assert.True(SettleRule.IsSettled(true, true, false, false, false, 0f));

        [Fact]
        public void A_stale_grounded_flag_without_floor_is_not_settled() =>
            Assert.False(SettleRule.IsSettled(true, false, false, false, false, 0f));

        [Fact]
        public void The_limit_settles_a_knight_that_never_lands() =>
            Assert.True(SettleRule.IsSettled(false, false, false, false, false, SettleRule.LimitSeconds));
    }
}
