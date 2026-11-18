using Sincroniza.Core.Barrier;
using Xunit;

namespace Sincroniza.Core.Tests.Barrier
{
    public class BarrierSessionTests
    {
        [Fact]
        public void A_release_after_cancel_still_authorizes_the_shared_boss_to_run()
        {
            var session = new BarrierSession();
            session.StartReached("gruz-mother", true);
            session.LeaveRequested();
            Assert.Equal(BarrierDecision.Release, session.ReleaseReceived("gruz-mother"));
            Assert.Equal(BarrierDecision.Release, session.StartReached("gruz-mother", true));
            Assert.False(session.IsWaiting);
        }

        [Fact]
        public void A_release_before_a_second_local_entry_does_not_start_another_wait()
        {
            var session = new BarrierSession();
            Assert.Equal(BarrierDecision.Release, session.ReleaseReceived("nosk"));
            Assert.Equal(BarrierDecision.Release, session.StartReached("nosk", true));
        }
        [Fact]
        public void The_player_cannot_leave_during_the_countdown()
        {
            var session = new BarrierSession();
            session.StartReached("hornet-1", connected: true);
            Assert.True(session.CountdownReceived("hornet-1", running: true));
            Assert.Equal(BarrierDecision.None, session.LeaveRequested());
            Assert.Equal("hornet-1", session.WaitingAt);
        }

        [Fact]
        public void A_cancelled_countdown_lets_the_player_leave_again()
        {
            var session = new BarrierSession();
            session.StartReached("hornet-1", connected: true);
            session.CountdownReceived("hornet-1", running: true);
            session.CountdownReceived("hornet-1", running: false);
            Assert.Equal(BarrierDecision.Leave, session.LeaveRequested());
        }

        [Fact]
        public void A_countdown_for_another_fight_is_ignored()
        {
            var session = new BarrierSession();
            session.StartReached("hornet-1", connected: true);
            Assert.False(session.CountdownReceived("false-knight", running: true));
            Assert.False(session.IsCounting);
        }

        [Fact]
        public void The_release_ends_the_countdown()
        {
            var session = new BarrierSession();
            session.StartReached("hornet-1", connected: true);
            session.CountdownReceived("hornet-1", running: true);
            Assert.Equal(BarrierDecision.Release, session.ReleaseReceived("hornet-1"));
            Assert.False(session.IsCounting);
        }

        [Fact]
        public void Reaching_a_start_while_connected_waits()
        {
            var session = new BarrierSession();
            Assert.Equal(BarrierDecision.Wait, session.StartReached("false-knight", connected: true));
            Assert.Equal("false-knight", session.WaitingAt);
        }

        [Fact]
        public void Without_a_server_the_fight_starts_as_usual()
        {
            var session = new BarrierSession();
            Assert.Equal(BarrierDecision.Release, session.StartReached("false-knight", connected: false));
            Assert.False(session.IsWaiting);
        }

        [Fact]
        public void The_release_for_the_waited_fight_starts_it()
        {
            var session = new BarrierSession();
            session.StartReached("false-knight", true);

            Assert.Equal(BarrierDecision.Release, session.ReleaseReceived("false-knight"));
            Assert.False(session.IsWaiting);
        }

        [Fact]
        public void A_release_for_another_fight_is_ignored()
        {
            var session = new BarrierSession();
            session.StartReached("false-knight", true);

            Assert.Equal(BarrierDecision.None, session.ReleaseReceived("hornet-1"));
            Assert.True(session.IsWaiting);
        }

        [Fact]
        public void A_recurring_attack_or_another_entrance_does_not_restart_the_wait()
        {
            var session = new BarrierSession();
            session.StartReached("massive-moss-charger", true);
            session.ReleaseReceived("massive-moss-charger");
            Assert.Equal(BarrierDecision.Release, session.StartReached("massive-moss-charger", true));
            Assert.False(session.IsWaiting);
            Assert.Equal(BarrierDecision.Wait, session.StartReached("hornet-1", true));
        }

        [Fact]
        public void Returning_to_the_room_requires_waiting_for_a_new_encounter()
        {
            var session = new BarrierSession();
            session.StartReached("nosk", true);
            session.ReleaseReceived("nosk");
            session.SceneChanged();
            Assert.Equal(BarrierDecision.Wait, session.StartReached("nosk", true));
        }

        [Fact]
        public void Leaving_frees_the_knight_but_keeps_the_start_held()
        {
            var session = new BarrierSession();
            session.StartReached("false-knight", true);

            Assert.Equal(BarrierDecision.Leave, session.LeaveRequested());
            Assert.True(session.HasLeft("false-knight"));
            Assert.Equal(BarrierDecision.None, session.StartReached("false-knight", true));
        }

        [Fact]
        public void Walking_away_after_leaving_rearms_the_start()
        {
            var session = new BarrierSession();
            session.StartReached("false-knight", true);
            session.LeaveRequested();

            Assert.Equal(BarrierDecision.Rearm, session.AwayFromStart("false-knight"));
            Assert.Equal(BarrierDecision.Wait, session.StartReached("false-knight", true));
        }

        [Fact]
        public void Being_away_without_having_left_changes_nothing()
        {
            Assert.Equal(BarrierDecision.None, new BarrierSession().AwayFromStart("false-knight"));
        }

        [Fact]
        public void A_second_start_while_waiting_is_ignored()
        {
            var session = new BarrierSession();
            session.StartReached("hornet-1", true);
            Assert.Equal(BarrierDecision.None, session.StartReached("hornet-1", true));
        }

        [Fact]
        public void Leaving_without_waiting_does_nothing()
        {
            Assert.Equal(BarrierDecision.None, new BarrierSession().LeaveRequested());
        }

        [Fact]
        public void A_disconnection_releases_a_held_fight()
        {
            var session = new BarrierSession();
            session.StartReached("false-knight", true);
            Assert.Equal(BarrierDecision.Release, session.Disconnected());
        }

        [Fact]
        public void A_new_room_clears_everything()
        {
            var session = new BarrierSession();
            session.StartReached("false-knight", true);
            session.LeaveRequested();

            session.SceneChanged();

            Assert.False(session.HasLeft("false-knight"));
            Assert.False(session.IsWaiting);
        }
    }
}
