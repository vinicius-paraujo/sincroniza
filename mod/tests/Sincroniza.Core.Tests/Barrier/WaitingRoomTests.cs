using System.Collections.Generic;
using Sincroniza.Core.Barrier;
using Xunit;

namespace Sincroniza.Core.Tests.Barrier {
    public class WaitingRoomTests {
        private readonly List<string> _started = new List<string>();
        private readonly List<string> _changed = new List<string>();

        private WaitingRoom Room(int players) {
            var room = new WaitingRoom(players);
            room.FightReady += _started.Add;
            room.Changed += _changed.Add;
            return room;
        }

        [Fact]
        public void The_fight_waits_until_everyone_arrives() {
            var room = Room(2);
            room.Arrive("false-knight", 1);

            Assert.Empty(_started);
            Assert.Equal(1, room.Waiting("false-knight"));
        }

        [Fact]
        public void The_last_arrival_starts_the_fight_at_once() {
            var room = Room(2);
            room.Arrive("false-knight", 1);
            room.Arrive("false-knight", 2);

            Assert.Equal(new[] { "false-knight" }, _started);
            Assert.Equal(0, room.Waiting("false-knight"));
        }

        [Fact]
        public void A_single_player_starts_immediately() {
            Room(1).Arrive("hornet-1", 1);
            Assert.Equal(new[] { "hornet-1" }, _started);
        }

        [Fact]
        public void Arriving_twice_counts_once() {
            var room = Room(3);
            room.Arrive("false-knight", 1);
            room.Arrive("false-knight", 1);

            Assert.Equal(1, room.Waiting("false-knight"));
            Assert.Single(_changed);
        }

        [Fact]
        public void A_player_who_leaves_is_no_longer_counted() {
            var room = Room(2);
            room.Arrive("false-knight", 1);
            room.Leave("false-knight", 1);
            room.Arrive("false-knight", 2);

            Assert.Empty(_started);
            Assert.False(room.IsWaiting("false-knight", 1));
        }

        [Fact]
        public void Waiting_at_another_fight_leaves_the_previous_one() {
            var room = Room(2);
            room.Arrive("false-knight", 1);
            room.Arrive("hornet-1", 1);

            Assert.Equal(0, room.Waiting("false-knight"));
            Assert.Equal(1, room.Waiting("hornet-1"));
        }

        [Fact]
        public void A_disconnection_that_lowers_n_can_start_the_fight() {
            var room = Room(3);
            room.Arrive("mantis-lords", 1);
            room.Arrive("mantis-lords", 2);

            room.Remove(3);
            room.SetPlayerCount(2);

            Assert.Equal(new[] { "mantis-lords" }, _started);
        }

        [Fact]
        public void A_disconnected_player_stops_waiting() {
            var room = Room(3);
            room.Arrive("mantis-lords", 1);
            room.Remove(1);

            Assert.Equal(0, room.Waiting("mantis-lords"));
        }

        [Fact]
        public void Fights_are_counted_separately() {
            var room = Room(2);
            room.Arrive("false-knight", 1);
            room.Arrive("hornet-1", 2);

            Assert.Empty(_started);
        }

        [Fact]
        public void Without_players_nothing_starts() {
            var room = Room(0);
            room.SetPlayerCount(0);
            Assert.Empty(_started);
        }
    }
}
