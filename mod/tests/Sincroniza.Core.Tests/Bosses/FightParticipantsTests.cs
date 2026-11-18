using Sincroniza.Core.Bosses;
using Sincroniza.Core.Session;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses
{
    public class FightParticipantsTests
    {
        [Fact]
        public void A_departure_forfeits_only_that_player_and_preserves_the_original_balance()
        {
            var fight = new FightParticipants(new ushort[] { 1, 2, 3 });
            Assert.False(fight.LeaveArena(99));
            Assert.True(fight.LeaveArena(2));
            Assert.True(fight.Active); Assert.False(fight.CanFight(2));
            Assert.True(fight.CanFight(1)); Assert.True(fight.CanFight(3));
            fight.Report(2, CombatStatus.Alive);
            Assert.False(fight.CanFight(2)); Assert.Equal(3, fight.InitialCount);
            Assert.False(fight.LeaveArena(2));
            fight.Disconnect(2); Assert.Equal(3, fight.InitialCount);
        }
        [Theory]
        [InlineData(CombatStatus.Dead)]
        [InlineData(CombatStatus.Spectating)]
        public void Native_death_travel_is_not_a_second_withdrawal(CombatStatus status)
        {
            var fight = new FightParticipants(new ushort[] { 1, 2 });
            fight.Report(1, status);
            Assert.False(fight.LeaveArena(1)); Assert.True(fight.Active);
            Assert.True(fight.LeaveArena(2)); Assert.False(fight.Active); Assert.False(fight.Victory);
        }

        [Fact]
        public void The_last_death_ends_the_fight_without_a_victory()
        {
            var fight = new FightParticipants(new ushort[] { 1, 2 });
            Assert.False(fight.Report(1, CombatStatus.Dead));
            Assert.False(fight.Report(99, CombatStatus.Dead));
            Assert.True(fight.Report(2, CombatStatus.Dead));
            Assert.False(fight.Active);
            Assert.False(fight.Victory);
            Assert.False(fight.Complete());
        }

        [Fact]
        public void Respawning_does_not_reintroduce_a_dead_participant()
        {
            var fight = new FightParticipants(new ushort[] { 1, 2 });
            fight.Report(1, CombatStatus.Dead);
            fight.Report(1, CombatStatus.Alive);
            Assert.True(fight.Disconnect(2));
        }

        [Fact]
        public void An_abandoned_fight_ends_once_without_a_victory()
        {
            var fight = new FightParticipants(new ushort[] { 1, 2 });
            Assert.True(fight.Abandon());
            Assert.False(fight.Abandon());
            Assert.False(fight.Active);
            Assert.False(fight.Victory);
            Assert.False(fight.Complete());
        }

        [Fact]
        public void Victory_is_applied_only_once()
        {
            var fight = new FightParticipants(new ushort[] { 1, 2 });
            Assert.True(fight.Complete());
            Assert.False(fight.Complete());
            Assert.False(fight.Report(1, CombatStatus.Dead));
            Assert.False(fight.Disconnect(2));
            Assert.True(fight.Victory);
        }
    }
}
