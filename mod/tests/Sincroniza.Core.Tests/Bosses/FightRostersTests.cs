using Sincroniza.Core.Bosses;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses;

public class FightRostersTests
{
    [Fact]
    public void Each_room_keeps_its_own_fight()
    {
        var rosters = new FightRosters();
        rosters.Of("arena").Update("fight", "arena", 1, 1, 2, true, true, new ushort[] { 1, 2 });
        rosters.Of("cave").Update("other", "cave", 2, 2, 1, true, false, new ushort[] { 3 });
        Assert.True(rosters.LocalCanFight("arena")); Assert.False(rosters.LocalCanFight("cave"));
        Assert.True(rosters.CanFight(3, "cave")); Assert.False(rosters.CanFight(3, "arena"));
        Assert.True(rosters.CanFight(3, "town"));

        rosters.Of("cave").Update("other", "cave", 2, 3, 1, false, false, new ushort[0]);
        Assert.Null(rosters.In("cave")); Assert.False(rosters.IsActive(2));
        Assert.True(rosters.LocalCanFight("cave"));
        Assert.Equal(2, rosters.In("arena").InitialCount); Assert.True(rosters.IsActive(1));
    }
}
