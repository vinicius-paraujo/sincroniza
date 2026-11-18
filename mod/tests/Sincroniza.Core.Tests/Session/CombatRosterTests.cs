using Sincroniza.Core.Session;
using Xunit;

namespace Sincroniza.Core.Tests.Session
{
    public class CombatRosterTests
    {
        [Fact]
        public void A_player_is_unknown_until_it_reports_a_state()
        {
            Assert.Equal(CombatStatus.Unknown, new CombatRoster().StatusOf(5));
        }

        [Fact]
        public void A_late_alive_report_cannot_undo_death_or_spectating()
        {
            var roster = new CombatRoster();
            Assert.True(roster.Update(5, CombatStatus.Alive, 1));
            Assert.True(roster.Update(5, CombatStatus.Dead, 2));
            Assert.False(roster.Update(5, CombatStatus.Alive, 1));
            Assert.Equal(CombatStatus.Dead, roster.StatusOf(5));
            Assert.True(roster.Update(5, CombatStatus.Spectating, 3));
            Assert.False(roster.Update(5, CombatStatus.Dead, 2));
            Assert.Equal(CombatStatus.Spectating, roster.StatusOf(5));
        }

        [Fact]
        public void Sequences_are_independent_per_player_and_can_wrap()
        {
            var roster = new CombatRoster();
            roster.Update(5, CombatStatus.Alive, uint.MaxValue);
            Assert.True(roster.Update(6, CombatStatus.Alive, 1));
            Assert.True(roster.Update(5, CombatStatus.Dead, 0));
            Assert.False(roster.Update(5, CombatStatus.Alive, uint.MaxValue));
        }

        [Fact]
        public void A_disconnected_id_can_be_reused_with_a_new_sequence()
        {
            var roster = new CombatRoster();
            roster.Update(5, CombatStatus.Dead, 100);
            roster.Remove(5);
            Assert.Equal(CombatStatus.Unknown, roster.StatusOf(5));
            Assert.True(roster.Update(5, CombatStatus.Alive, 1));
            roster.Clear();
            Assert.Empty(roster.Players);
        }

        [Theory]
        [InlineData(CombatStatus.Unknown)]
        [InlineData((CombatStatus)255)]
        public void Invalid_reports_do_not_replace_a_valid_state(CombatStatus invalid)
        {
            var roster = new CombatRoster();
            roster.Update(5, CombatStatus.Alive, 1);
            Assert.False(roster.Update(5, invalid, 2));
            Assert.Equal(CombatStatus.Alive, roster.StatusOf(5));
        }
    }
}
