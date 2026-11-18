using System.Collections.Generic;
using Sincroniza.Core.Bosses.Retreat;
using Sincroniza.Core.Helper;
using Xunit;

namespace Sincroniza.Core.Tests.Helper
{
    public class HelperJourneyTests
    {
        [Theory]
        [InlineData(0f, 1.5f)]
        [InlineData(10f, 1.75f)]
        [InlineData(20f, 2f)]
        [InlineData(80f, 2f)]
        public void A_carry_takes_longer_the_farther_it_goes_within_its_bounds(float distance, float seconds)
        {
            Assert.Equal(seconds, HelperFlight.DurationFor(distance), 3);
        }

        [Fact]
        public void A_carry_appears_holds_flies_and_lets_go_at_the_destination()
        {
            var flight = new HelperFlight(0f, 0f, 10f, 4f);
            Assert.Equal(HelperPhase.Appear, flight.At(0f).Phase);
            Assert.False(flight.At(0f).Holding);
            Assert.Equal(HelperFlight.ArrivalHeight, flight.At(0f).HelperY, 3);
            var middle = flight.At(flight.Duration * 0.6f);
            Assert.Equal(HelperPhase.Carry, middle.Phase);
            Assert.True(middle.Holding);
            Assert.Equal(middle.KnightY + HelperFlight.HoldHeight, middle.HelperY, 3);
            var end = flight.At(flight.Duration);
            Assert.Equal(HelperPhase.Hover, end.Phase);
            Assert.Equal(10f, end.KnightX, 3);
            Assert.Equal(4f, end.KnightY, 3);
            Assert.True(flight.Released(flight.Duration));
        }

        [Fact]
        public void The_helper_flies_away_as_soon_as_it_sets_the_knight_down()
        {
            var journey = new HelperJourney(0f, 0f, 5f, 0f, 30f, 2f);
            Assert.Equal(HelperMessageKind.Carry, journey.TakeAnnounced()?.Kind);
            journey.Advance(0.5f);
            Assert.True(journey.Holding);
            journey.Advance(2f);
            Assert.True(journey.KnightWalks);
            Assert.False(journey.Holding);
            Assert.Equal(HelperMessageKind.Depart, journey.TakeAnnounced()?.Kind);
            Assert.True(journey.Visible);
            journey.Advance(HelperFlight.DepartSeconds);
            Assert.False(journey.Visible);
            journey.KnightArrived();
            Assert.Equal(HelperStage.Done, journey.Stage);
            Assert.False(journey.Rescued);
        }

        [Fact]
        public void A_stuck_knight_is_carried_once_to_the_end_from_where_the_helper_hovered()
        {
            var journey = new HelperJourney(0f, 0f, 5f, 0f, 30f, 2f);
            journey.Advance(2.5f);
            journey.TakeAnnounced();
            journey.KnightStuck(8f, -3f);
            Assert.Equal(HelperStage.Rescuing, journey.Stage);
            var message = journey.TakeAnnounced().Value;
            Assert.Equal(8f, message.FromX);
            Assert.Equal(30f, message.ToX);
            Assert.Equal(8f, message.StartX, 3);
            Assert.Equal(-3f + HelperFlight.ArrivalHeight, message.StartY, 3);
            journey.Advance(journey.Flight.Duration);
            Assert.True(journey.Rescued);
            Assert.Equal(HelperStage.Departing, journey.Stage);
            journey.KnightStuck(0f, 0f);
            Assert.Equal(HelperStage.Departing, journey.Stage);
        }

        [Fact]
        public void Another_players_game_draws_the_same_flight_from_the_announced_points()
        {
            var journey = new HelperJourney(0f, 0f, 12f, 3f, 30f, 2f);
            var replay = new HelperReplay();
            replay.Receive(journey.TakeAnnounced().Value);
            journey.Advance(1f);
            replay.Advance(1f);
            Assert.Equal(journey.Pose.HelperX, replay.Pose.HelperX, 3);
            Assert.Equal(journey.Pose.HelperY, replay.Pose.HelperY, 3);
            journey.Abandon();
            replay.Receive(journey.TakeAnnounced().Value);
            replay.Advance(HelperFlight.DepartSeconds);
            Assert.False(replay.Visible);
        }

        [Fact]
        public void The_helper_sets_the_knight_on_the_nearest_ground_point_whatever_floor_it_is_on()
        {
            var path = new List<RetreatPoint> {
                new RetreatPoint { X = 44f, Y = 8f, Grounded = true },
                new RetreatPoint { X = 34f, Y = 9f, Grounded = false },
                new RetreatPoint { X = 31f, Y = 8.5f, Grounded = true },
                new RetreatPoint { X = 17f, Y = 12f, Grounded = true },
            };
            Assert.Equal(2, RetreatPath.Closest(path, 31f, 1.4f));
        }
    }
}
