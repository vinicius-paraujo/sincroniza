using Sincroniza.Core.Bosses.Targeting;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses.Targeting
{
    public class NearestTargetTests
    {
        private static TargetCandidate Player(int id, double x, double y) =>
            new TargetCandidate { Id = id, X = x, Y = y, Alive = true, Present = true };

        [Fact]
        public void Chooses_by_distance_from_the_boss_in_both_axes()
        {
            var players = new[] { Player(1, 10, 18), Player(2, 13, 14) };
            Assert.Equal(2, NearestTarget.Choose(10, 10, players));
        }

        [Theory]
        [InlineData(false, true, false)]
        [InlineData(true, false, false)]
        [InlineData(true, true, true)]
        public void Excludes_dead_absent_and_spectating_players(bool alive, bool present, bool spectating)
        {
            var excluded = Player(1, 0, 0);
            excluded.Alive = alive;
            excluded.Present = present;
            excluded.Spectating = spectating;
            Assert.Equal(2, NearestTarget.Choose(0, 0, new[] { excluded, Player(2, 8, 0) }));
        }

        [Fact]
        public void Returns_no_target_without_an_eligible_player()
        {
            Assert.Null(NearestTarget.Choose(0, 0, new TargetCandidate[0]));
            Assert.Null(NearestTarget.Choose(0, 0, new[] { new TargetCandidate() }));
        }

        [Fact]
        public void Reconsiders_positions_and_deaths_for_the_next_attack()
        {
            var first = Player(1, 1, 0);
            var second = Player(2, 10, 0);
            var players = new[] { first, second };
            Assert.Equal(1, NearestTarget.Choose(0, 0, players));
            second.X = 0;
            Assert.Equal(2, NearestTarget.Choose(0, 0, players));
            second.Alive = false;
            Assert.Equal(1, NearestTarget.Choose(0, 0, players));
        }

        [Fact]
        public void Each_boss_chooses_from_its_own_position()
        {
            var players = new[] { Player(1, -5, 0), Player(2, 5, 0) };
            Assert.Equal(1, NearestTarget.Choose(-10, 0, players));
            Assert.Equal(2, NearestTarget.Choose(10, 0, players));
        }

        [Fact]
        public void Equal_distances_do_not_depend_on_enumeration_order()
        {
            var first = Player(1, -1, 0);
            var second = Player(2, 1, 0);
            Assert.Equal(1, NearestTarget.Choose(0, 0, new[] { first, second }));
            Assert.Equal(1, NearestTarget.Choose(0, 0, new[] { second, first }));
        }

        [Theory]
        [InlineData(double.NaN)]
        [InlineData(double.PositiveInfinity)]
        [InlineData(double.NegativeInfinity)]
        public void Invalid_positions_are_not_targets(double x)
        {
            Assert.Equal(2, NearestTarget.Choose(0, 0, new[] { Player(1, x, 0), Player(2, 1, 0) }));
        }
    }
}
