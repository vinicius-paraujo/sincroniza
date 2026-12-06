using Sincroniza.Core.Currency;
using Xunit;

namespace Sincroniza.Core.Tests.Currency;

public class EnemyCoinsTests
{
    [Fact]
    public void Two_players_collecting_the_same_coin_credit_one_reward()
    {
        var coins = new EnemyCoins();
        EnemyCoin coin = coins.Spawn(0, 1, "Crossroads_01", 5);
        Assert.Equal(5, coins.Collect(coin.Id, "Crossroads_01"));
        Assert.Equal(0, coins.Collect(coin.Id, "Crossroads_01"));
    }

    [Fact]
    public void A_repeated_spawn_does_not_create_another_coin_or_revive_a_collected_one()
    {
        var coins = new EnemyCoins();
        EnemyCoin coin = coins.Spawn(0, 1, "room", 1);
        coins.Collect(coin.Id, "room");
        Assert.Same(coin, coins.Spawn(0, 1, "room", 1));
        Assert.Equal(0, coins.Collect(coin.Id, "room"));
    }

    [Fact]
    public void Another_scene_cannot_collect_a_coin()
    {
        var coins = new EnemyCoins();
        EnemyCoin coin = coins.Spawn(0, 1, "arena", 25);
        Assert.Equal(0, coins.Collect(coin.Id, "Town"));
        Assert.Equal(25, coins.Collect(coin.Id, "arena"));
    }

    [Fact]
    public void A_scene_host_leaving_does_not_remove_coins_still_available_to_others()
    {
        var coins = new EnemyCoins();
        EnemyCoin coin = coins.Spawn(0, 1, "room", 1);
        coins.Disconnect(0);
        Assert.Equal(1, coins.Collect(coin.Id, "room"));
        Assert.NotEqual(coin.Id, coins.Spawn(0, 1, "room", 1).Id);
    }

    [Fact]
    public void An_empty_room_discards_its_coins_and_rejects_delayed_spawns()
    {
        var coins = new EnemyCoins();
        EnemyCoin coin = coins.Spawn(0, 1, "room", 1);
        coins.LeaveScene("room");
        Assert.Equal(0, coins.Collect(coin.Id, "room"));
        Assert.Null(coins.Spawn(0, 1, "room", 1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(1000)]
    public void Only_native_coin_denominations_can_be_spawned(int value)
    {
        Assert.Null(new EnemyCoins().Spawn(0, 1, "room", value));
    }

    [Fact]
    public void Only_the_game_that_made_a_coin_may_place_it_while_it_lies_in_its_room()
    {
        var coins = new EnemyCoins();
        EnemyCoin coin = coins.Spawn(0, 1, "room", 1);
        Assert.True(coins.MayPlace(coin.Id, 0, "room"));
        Assert.False(coins.MayPlace(coin.Id, 1, "room"));
        Assert.False(coins.MayPlace(coin.Id, 0, "other"));
        coins.Collect(coin.Id, "room");
        Assert.False(coins.MayPlace(coin.Id, 0, "room"));
    }
}
