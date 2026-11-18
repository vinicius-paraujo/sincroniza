using Sincroniza.Core.Spectating;
using Xunit;

namespace Sincroniza.Core.Tests.Spectating
{
    public class SpectatorSessionTests
    {
        [Fact]
        public void A_return_whose_entry_never_finishes_leaves_for_the_bench()
        {
            var session = new SpectatorSession();
            session.Die("gruz-mother", 1); session.RespawnReady();
            Assert.False(session.EntryStalled(true, SpectatorSession.EntrySeconds - 1f));
            Assert.True(session.EntryStalled(true, 1f));
            Assert.Equal(SpectatorPhase.Leaving, session.Phase);
        }

        [Fact]
        public void An_exit_after_the_fight_ended_does_not_wait_forever_for_the_entry()
        {
            var session = new SpectatorSession();
            session.Die("gruz-mother", 1); session.RespawnReady(); session.End("gruz-mother", 1);
            Assert.True(session.EntryStalled(true, SpectatorSession.EntrySeconds));
            Assert.Equal(SpectatorPhase.Leaving, session.Phase);
        }

        [Fact]
        public void A_finished_entry_never_stalls()
        {
            var session = new SpectatorSession();
            session.Die("gruz-mother", 1); session.RespawnReady();
            session.EntryStalled(true, SpectatorSession.EntrySeconds - 1f);
            Assert.False(session.EntryStalled(false, 5f));
            Assert.False(session.EntryStalled(true, 2f));
            Assert.Equal(SpectatorPhase.Returning, session.Phase);
        }

        [Fact]
        public void A_death_that_never_respawns_releases_the_screen()
        {
            var session = new SpectatorSession();
            session.Die("gruz-mother", 1);
            Assert.False(session.DeathStalled(SpectatorSession.DeathSeconds - 1f));
            Assert.Equal(SpectatorPhase.Dying, session.Phase);
            Assert.True(session.DeathStalled(1f));
            Assert.Equal(SpectatorPhase.None, session.Phase);
        }

        [Fact]
        public void Both_watchdogs_count_separately_in_the_same_frame()
        {
            var session = new SpectatorSession();
            session.Die("gruz-mother", 1); session.RespawnReady();
            for (var i = 0; i < 16; i++) { session.DeathStalled(1f); session.EntryStalled(true, 1f); }
            Assert.Equal(SpectatorPhase.Leaving, session.Phase);
        }

        [Fact]
        public void Voluntary_observation_enters_without_death_and_ends_with_its_own_attempt()
        {
            var session = new SpectatorSession();
            Assert.True(session.Observe("fight", 2)); Assert.False(session.RespawnReady());
            Assert.Equal(SpectatorPhase.Returning, session.Phase);
            session.Arrived(); Assert.Equal(SpectatorPhase.Watching, session.Phase);
            session.End("fight", 1); Assert.Equal(SpectatorPhase.Watching, session.Phase);
            session.End("fight", 2); Assert.Equal(SpectatorPhase.Leaving, session.Phase);
            session.Reset(); Assert.True(session.Die("fight", 3));
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(false, true)]
        public void Missing_target_or_unfinished_reveal_cannot_hold_the_screen_indefinitely(bool target, bool camera)
        {
            var session = Watching();
            session.Tick(target, camera, 9f);
            Assert.Equal(SpectatorPhase.Watching, session.Phase);
            session.Tick(target, camera, 1f);
            Assert.Equal(SpectatorPhase.Leaving, session.Phase);
        }

        [Fact]
        public void A_transient_target_replacement_does_not_cancel_the_spectator()
        {
            var session = Watching();
            session.Tick(false, true, 9f);
            session.Tick(true, true, 0.1f);
            session.Tick(false, true, 2f);
            Assert.Equal(SpectatorPhase.Watching, session.Phase);
        }

        [Fact]
        public void A_second_spectator_has_its_own_recovery_and_repeated_attempts_reset_it()
        {
            var first = Watching(); var second = Watching();
            first.Tick(true, true, 10f);
            second.Tick(true, false, 10f);
            Assert.Equal(SpectatorPhase.Watching, first.Phase);
            Assert.Equal(SpectatorPhase.Leaving, second.Phase);
            second.Reset(); second.Die("false-knight", 2); second.RespawnReady(); second.Arrived();
            second.Tick(true, true, 0.1f); second.Tick(false, false, 1f);
            Assert.Equal(SpectatorPhase.Watching, second.Phase);
        }

        private static SpectatorSession Watching()
        {
            var session = new SpectatorSession(); session.Die("false-knight", 1); session.RespawnReady(); session.Arrived();
            return session;
        }

        [Fact]
        public void Death_waits_for_the_original_respawn_point_before_returning()
        {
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
        public void A_fight_ending_during_death_does_not_skip_the_death_sequence()
        {
            var session = new SpectatorSession();
            session.Die("false-knight", 1);
            session.End("false-knight", 1);
            Assert.Equal(SpectatorPhase.Dying, session.Phase);
            Assert.False(session.RespawnReady());
            Assert.Equal(SpectatorPhase.Leaving, session.Phase);
        }

        [Fact]
        public void A_late_end_from_an_older_fight_does_not_cancel_the_return()
        {
            var session = new SpectatorSession();
            session.Die("false-knight", 2);
            session.End("false-knight", 1);
            Assert.True(session.RespawnReady());
        }

        [Fact]
        public void Disconnect_during_loading_returns_to_the_bench()
        {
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
