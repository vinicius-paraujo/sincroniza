using Sincroniza.Core.Session;
using Xunit;

namespace Sincroniza.Core.Tests.Session
{
    public class ConnectedPlayersTests
    {
        [Fact]
        public void Starts_with_no_players()
        {
            Assert.Equal(0, new ConnectedPlayers().Count);
        }

        [Fact]
        public void Each_connection_increases_n()
        {
            var players = new ConnectedPlayers();
            Assert.True(players.Add(1));
            Assert.True(players.Add(2));
            Assert.Equal(2, players.Count);
        }

        [Fact]
        public void A_repeated_connection_does_not_count_twice()
        {
            var players = new ConnectedPlayers();
            players.Add(1);
            Assert.False(players.Add(1));
            Assert.Equal(1, players.Count);
        }

        [Fact]
        public void A_disconnection_decreases_n()
        {
            var players = new ConnectedPlayers();
            players.Add(1);
            players.Add(2);
            Assert.True(players.Remove(1));
            Assert.Equal(1, players.Count);
        }

        [Fact]
        public void An_unknown_disconnection_is_ignored()
        {
            var players = new ConnectedPlayers();
            players.Add(1);
            Assert.False(players.Remove(7));
            Assert.Equal(1, players.Count);
        }
    }
}
