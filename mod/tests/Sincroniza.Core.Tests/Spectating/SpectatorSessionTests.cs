using Sincroniza.Core.Spectating;
using Xunit;

namespace Sincroniza.Core.Tests.Spectating {
    public class SpectatorSessionTests {
        [Fact]
        public void Death_waits_for_the_original_respawn_point_before_returning() {
            var session = new SpectatorSession();
            Assert.True(session.Die("false-knight", 1));
            Assert.Equal(SpectatorPhase.Dying, session.Phase);
            Assert.False(session.Die("hornet-1", 2));
            Assert.True(session.RespawnReady());
            Assert.Equal(SpectatorPhase.Returning, session.Phase);
            session.Arrived();
            Assert.Equal(SpectatorPhase.Watching, session.Phase);
            session.End("false-knight", 1);
            Assert.Equal(SpectatorPhase.Leaving, session.Phase);
        }

        [Fact]
        public void A_fight_ending_during_death_does_not_skip_the_death_sequence() {
            var session = new SpectatorSession();
            session.Die("false-knight", 1);
            session.End("false-knight", 1);
            Assert.Equal(SpectatorPhase.Dying, session.Phase);
            Assert.False(session.RespawnReady());
            Assert.Equal(SpectatorPhase.Leaving, session.Phase);
        }

        [Fact]
        public void A_late_end_from_an_older_fight_does_not_cancel_the_return() {
            var session = new SpectatorSession();
            session.Die("false-knight", 2);
            session.End("false-knight", 1);
            Assert.True(session.RespawnReady());
        }

        [Fact]
        public void Disconnect_during_loading_returns_to_the_bench() {
            var session = new SpectatorSession();
            session.Die("false-knight", 1);
            session.RespawnReady();
            session.Disconnect();
            session.Arrived();
            Assert.Equal(SpectatorPhase.Leaving, session.Phase);
            session.Reset();
            Assert.Equal(SpectatorPhase.None, session.Phase);
            Assert.True(session.Die("hornet-1", 2));
        }
    }
}
