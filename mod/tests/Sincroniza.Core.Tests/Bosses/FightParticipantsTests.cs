using Sincroniza.Core.Bosses;
using Sincroniza.Core.Session;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses {
    public class FightParticipantsTests {
        [Fact]
        public void The_last_death_ends_the_fight_without_a_victory() {
            var fight = new FightParticipants(new ushort[] { 1, 2 });
            Assert.False(fight.Report(1, CombatStatus.Dead));
            Assert.False(fight.Report(99, CombatStatus.Dead));
            Assert.True(fight.Report(2, CombatStatus.Dead));
            Assert.False(fight.Active);
            Assert.False(fight.Victory);
            Assert.False(fight.Complete());
        }

        [Fact]
        public void Respawning_does_not_reintroduce_a_dead_participant() {
            var fight = new FightParticipants(new ushort[] { 1, 2 });
            fight.Report(1, CombatStatus.Dead);
            fight.Report(1, CombatStatus.Alive);
            Assert.True(fight.Disconnect(2));
        }

        [Fact]
        public void An_abandoned_fight_ends_once_without_a_victory() {
            var fight = new FightParticipants(new ushort[] { 1, 2 });
            Assert.True(fight.Abandon());
            Assert.False(fight.Abandon());
            Assert.False(fight.Active);
            Assert.False(fight.Victory);
            Assert.False(fight.Complete());
        }

        [Fact]
        public void Victory_is_applied_only_once() {
            var fight = new FightParticipants(new ushort[] { 1, 2 });
            Assert.True(fight.Complete());
            Assert.False(fight.Complete());
            Assert.False(fight.Report(1, CombatStatus.Dead));
            Assert.False(fight.Disconnect(2));
            Assert.True(fight.Victory);
        }
    }
}
