using System.Collections.Generic;
using Sincroniza.Core.Benches;
using Xunit;

namespace Sincroniza.Core.Tests.Benches
{
    public class BenchSeatsTests
    {
        [Theory]
        [InlineData(0.5f, 1)]
        [InlineData(1.8f, 1)]
        [InlineData(2.4f, 3)]
        [InlineData(4.0f, 5)]
        [InlineData(40f, BenchSeats.MaxCount)]
        public void The_bench_width_decides_how_many_seats_fit(float width, int seats)
        {
            Assert.Equal(seats, BenchSeats.Count(width));
        }

        [Fact]
        public void The_first_player_sits_in_the_centre()
        {
            Assert.Equal(0, BenchSeats.Choose(3, new HashSet<int>(), 1));
        }

        [Theory]
        [InlineData(1, 1)]
        [InlineData(-1, -1)]
        public void The_second_player_sits_on_the_side_they_arrived_from(int side, int seat)
        {
            Assert.Equal(seat, BenchSeats.Choose(3, new HashSet<int> { 0 }, side));
        }

        [Fact]
        public void The_other_side_is_used_when_the_arrival_side_is_taken()
        {
            Assert.Equal(-1, BenchSeats.Choose(3, new HashSet<int> { 0, 1 }, 1));
        }

        [Fact]
        public void Nearer_seats_come_before_farther_ones()
        {
            Assert.Equal(-1, BenchSeats.Choose(5, new HashSet<int> { 0, 1 }, 1));
            Assert.Equal(2, BenchSeats.Choose(5, new HashSet<int> { 0, 1, -1 }, 1));
        }

        [Fact]
        public void A_full_bench_falls_back_to_the_centre()
        {
            Assert.Equal(0, BenchSeats.Choose(3, new HashSet<int> { 0, 1, -1 }, 1));
        }

        [Fact]
        public void A_single_seat_bench_always_uses_the_centre()
        {
            Assert.Equal(0, BenchSeats.Choose(1, new HashSet<int> { 0 }, -1));
        }

        [Fact]
        public void Seats_are_spaced_from_the_centre()
        {
            Assert.Equal(-BenchSeats.Spacing, BenchSeats.Offset(-1));
            Assert.Equal(2 * BenchSeats.Spacing, BenchSeats.Offset(2));
        }
    }
}
