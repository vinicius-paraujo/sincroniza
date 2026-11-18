using Sincroniza.Core.Benches;
using Xunit;

namespace Sincroniza.Core.Tests.Benches
{
    public class BenchOccupancyTests
    {
        private const string Bench = "Ruins1_29/RestBench";

        [Fact]
        public void Players_fill_the_seats_in_order_of_arrival()
        {
            var occupancy = new BenchOccupancy();
            Assert.Equal(0, occupancy.Claim(Bench, 1, 3, 1));
            Assert.Equal(1, occupancy.Claim(Bench, 2, 3, 1));
            Assert.Equal(-1, occupancy.Claim(Bench, 3, 3, 1));
        }

        [Fact]
        public void Two_players_claiming_at_once_get_different_seats()
        {
            var occupancy = new BenchOccupancy();
            var first = occupancy.Claim(Bench, 1, 3, 1);
            var second = occupancy.Claim(Bench, 2, 3, 1);
            Assert.NotEqual(first, second);
        }

        [Fact]
        public void A_released_seat_becomes_free_again()
        {
            var occupancy = new BenchOccupancy();
            occupancy.Claim(Bench, 1, 3, 1);
            occupancy.Release(1);
            Assert.Equal(0, occupancy.Claim(Bench, 2, 3, 1));
        }

        [Fact]
        public void Claiming_again_moves_the_player_instead_of_holding_two_seats()
        {
            var occupancy = new BenchOccupancy();
            occupancy.Claim(Bench, 1, 3, 1);
            occupancy.Claim("Town/RestBench", 1, 3, 1);
            Assert.Equal(0, occupancy.Claim(Bench, 2, 3, 1));
        }

        [Fact]
        public void Benches_are_independent()
        {
            var occupancy = new BenchOccupancy();
            occupancy.Claim(Bench, 1, 3, 1);
            Assert.Equal(0, occupancy.Claim("Town/RestBench", 2, 3, 1));
        }

        [Fact]
        public void A_full_bench_shares_the_centre_without_losing_its_occupant()
        {
            var occupancy = new BenchOccupancy();
            occupancy.Claim(Bench, 1, 1, 1);
            Assert.Equal(0, occupancy.Claim(Bench, 2, 1, 1));
            occupancy.Release(2);
            Assert.Equal(1, occupancy.Claim(Bench, 3, 3, 1));
        }

        [Fact]
        public void Releasing_a_player_without_a_seat_does_nothing()
        {
            new BenchOccupancy().Release(7);
        }
    }
}
