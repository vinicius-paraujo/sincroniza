using Sincroniza.Core.Session;
using Xunit;

namespace Sincroniza.Core.Tests.Session;

public class RoomHostingTests
{
    [Theory]
    [InlineData(CombatStatus.Unknown, true)]
    [InlineData(CombatStatus.Alive, true)]
    [InlineData(CombatStatus.Dead, false)]
    [InlineData(CombatStatus.Spectating, false)]
    public void Only_a_player_with_a_living_body_may_host_a_room(CombatStatus status, bool mayHost)
    {
        Assert.Equal(mayHost, RoomHosting.MayHost(status));
    }
}
