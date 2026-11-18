using Sincroniza.Core.Bosses;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses
{
    public class FightRosterTests
    {
        [Fact]
        public void Withdrawal_restricts_only_the_arena_until_the_attempt_ends()
        {
            var roster = new FightRoster();
            roster.Update("fight", "arena", 1, 1, 3, true, true, new ushort[] { 1, 2, 3 });
            roster.LeaveLocally("arena");
            Assert.False(roster.LocalCanFight("arena")); Assert.True(roster.LocalCanFight("outside"));
            roster.Update("fight", "arena", 1, 2, 3, true, true, new ushort[] { 1, 2, 3 });
            Assert.False(roster.LocalCanFight("arena"));
            roster.Update("fight", "arena", 1, 3, 3, true, false, new ushort[] { 2, 3 });
            Assert.False(roster.CanFight(1, "arena")); Assert.True(roster.CanFight(2, "arena"));
            Assert.Equal(3, roster.InitialCount);
            roster.Update("fight", "arena", 1, 4, 3, false, false, new ushort[0]);
            Assert.True(roster.LocalCanFight("arena"));
        }
        [Fact]
        public void Delayed_packets_cannot_restore_eligibility_and_new_attempts_restore_it()
        {
            var roster = new FightRoster();
            roster.Update("fight", "arena", 1, 2, 2, true, false, new ushort[] { 2 });
            Assert.False(roster.Update("fight", "arena", 1, 1, 2, true, true, new ushort[] { 1, 2 }));
            Assert.False(roster.LocalCanFight("arena"));
            roster.Update("fight", "arena", 2, 3, 2, true, true, new ushort[] { 1, 2 });
            Assert.True(roster.LocalCanFight("arena"));
            roster.Clear(); Assert.True(roster.LocalCanFight("arena"));
            Assert.True(roster.Update("new", "arena", 1, 1, 2, true, true, new ushort[] { 1, 2 }));
        }
    }
}
