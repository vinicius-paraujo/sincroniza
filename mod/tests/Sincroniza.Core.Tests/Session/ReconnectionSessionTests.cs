using Sincroniza.Core.Session;
using Xunit;

namespace Sincroniza.Core.Tests.Session
{
    public class ReconnectionSessionTests
    {
        [Fact]
        public void A_short_stall_freezes_and_thaws_without_reconnecting()
        {
            var session = new ReconnectionSession();
            session.Stall(0);
            Assert.True(session.Frozen);
            Assert.False(session.ShouldDropSession(4));

            session.Resume(4);
            Assert.False(session.Frozen);
            Assert.Equal(ReconnectionState.Restored, session.State);
            session.Tick(4 + ReconnectionSession.RestoredSeconds);
            Assert.Equal(ReconnectionState.Connected, session.State);
        }

        [Fact]
        public void A_long_stall_drops_the_session_and_retries_every_few_seconds()
        {
            var session = new ReconnectionSession();
            session.Stall(0);
            Assert.True(session.ShouldDropSession(ReconnectionSession.ReconnectAfterSeconds));

            session.Lost(10);
            Assert.True(session.ShouldAttempt(10));
            Assert.False(session.ShouldAttempt(12));
            Assert.True(session.ShouldAttempt(15));
            Assert.Equal(2, session.Attempt);
            Assert.True(session.Frozen);
        }

        [Fact]
        public void The_clock_keeps_running_from_the_stall_not_from_the_reconnect()
        {
            var session = new ReconnectionSession();
            session.Stall(0);
            session.Lost(10);
            Assert.Equal(30, session.Elapsed(30));
        }

        [Fact]
        public void A_timeout_without_a_stall_still_reconnects()
        {
            var session = new ReconnectionSession();
            session.Lost(50);
            Assert.Equal(ReconnectionState.Reconnecting, session.State);
            Assert.Equal(0, session.Elapsed(50));
        }

        [Fact]
        public void Connecting_again_restores_the_game()
        {
            var session = new ReconnectionSession();
            session.Stall(0);
            session.Lost(10);
            session.ShouldAttempt(10);
            session.Connected(13);
            Assert.False(session.Frozen);
            Assert.Equal(ReconnectionState.Restored, session.State);
        }

        [Fact]
        public void Two_minutes_without_the_server_give_up()
        {
            var session = new ReconnectionSession();
            session.Stall(0);
            session.Lost(10);
            session.Tick(ReconnectionSession.GiveUpSeconds - 1);
            Assert.Equal(ReconnectionState.Reconnecting, session.State);
            session.Tick(ReconnectionSession.GiveUpSeconds);
            Assert.Equal(ReconnectionState.Failed, session.State);
            Assert.False(session.Frozen);
            Assert.False(session.ShouldAttempt(ReconnectionSession.GiveUpSeconds + 10));
        }

        [Fact]
        public void A_late_answer_after_giving_up_changes_nothing()
        {
            var session = new ReconnectionSession();
            session.Lost(0);
            session.Tick(ReconnectionSession.GiveUpSeconds);
            session.Connected(ReconnectionSession.GiveUpSeconds + 1);
            session.Resume(ReconnectionSession.GiveUpSeconds + 1);
            Assert.Equal(ReconnectionState.Failed, session.State);
        }

        [Fact]
        public void Leaving_clears_everything()
        {
            var session = new ReconnectionSession();
            session.Stall(0);
            session.Lost(10);
            session.ShouldAttempt(10);
            session.Reset();
            Assert.Equal(ReconnectionState.Connected, session.State);
            Assert.Equal(0, session.Attempt);
        }
    }
}
