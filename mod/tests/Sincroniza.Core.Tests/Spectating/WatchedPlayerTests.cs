using Sincroniza.Core.Spectating;
using Xunit;

namespace Sincroniza.Core.Tests.Spectating;

public class WatchedPlayerTests
{
    [Fact]
    public void Cycles_in_a_stable_order_in_both_directions()
    {
        var watched = new WatchedPlayer();
        watched.Update(new ushort[] { 9, 2, 5 });
        Assert.Equal((ushort)2, watched.Current);
        watched.Move(-1);
        Assert.Equal((ushort)9, watched.Current);
        watched.Move(1);
        Assert.Equal((ushort)2, watched.Current);
        watched.Move(1);
        Assert.Equal((ushort)5, watched.Current);
        watched.Update(new ushort[] { 9, 2, 5 });
        Assert.Equal((ushort)5, watched.Current);
    }

    [Fact]
    public void Lists_the_living_players_in_the_order_the_switch_follows()
    {
        var watched = new WatchedPlayer();
        watched.Update(new ushort[] { 9, 2, 5 });
        Assert.Equal(new ushort[] { 2, 5, 9 }, watched.Players);
        watched.Update(new ushort[] { 9 });
        Assert.Equal(new ushort[] { 9 }, watched.Players);
    }

    [Fact]
    public void A_dead_or_disconnected_target_is_replaced_by_the_next_survivor()
    {
        var watched = new WatchedPlayer();
        watched.Update(new ushort[] { 2, 5, 9 });
        watched.Move(1);
        watched.Update(new ushort[] { 2, 9 });
        Assert.Equal((ushort)9, watched.Current);
        watched.Update(new ushort[] { 2 });
        Assert.Equal((ushort)2, watched.Current);
        watched.Update(new ushort[0]);
        watched.Move(1);
        Assert.Null(watched.Current);
        watched.Update(new ushort[] { 7 });
        Assert.Equal((ushort)7, watched.Current);
    }
}
