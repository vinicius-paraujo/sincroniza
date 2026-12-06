using Sincroniza.Core.Currency;
using Xunit;

namespace Sincroniza.Core.Tests.Currency;

public class RewardClaimsTests
{
    private const string Rock = "Geo Rock 2/Geo Rock";

    [Fact]
    public void Two_games_striking_at_the_same_count_are_paid_for_two_different_hits()
    {
        var claims = new RewardClaims();
        RewardDecision first = claims.Decide(0, 1, "room", Rock, "Hit", 4);
        RewardDecision second = claims.Decide(1, 1, "room", Rock, "Hit", 4);
        Assert.True(first.Granted); Assert.Equal(4, first.Number); Assert.Equal(3, first.Left);
        Assert.True(second.Granted); Assert.Equal(3, second.Number); Assert.Equal(2, second.Left);
    }

    [Fact]
    public void A_rock_pays_no_more_hits_than_it_started_with()
    {
        var claims = new RewardClaims();
        int paid = 0;
        uint claim = 0;
        // Both games strike every count from four down, as two copies that never hear from each other would.
        for (int count = 4; count >= 1; count--)
        {
            claim++;
            if (claims.Decide(0, claim, "room", Rock, "Hit", count).Granted) paid++;
            if (claims.Decide(1, claim, "room", Rock, "Hit", count).Granted) paid++;
        }
        Assert.Equal(4, paid);
    }

    [Fact]
    public void A_reward_paid_once_goes_to_the_first_game_only()
    {
        var claims = new RewardClaims();
        Assert.True(claims.Decide(1, 7, "room", "Chest/Chest Control", "Spawn Items", 0).Granted);
        Assert.False(claims.Decide(0, 3, "room", "Chest/Chest Control", "Spawn Items", 0).Granted);
        Assert.True(claims.Decide(0, 4, "room", Rock, "Destroy", 0).Granted);
        Assert.False(claims.Decide(1, 8, "room", Rock, "Destroy", 0).Granted);
    }

    [Fact]
    public void Every_coin_of_one_reward_shares_its_decision()
    {
        var claims = new RewardClaims();
        RewardDecision first = claims.Decide(0, 5, "room", "Chest/Chest Control", "Spawn Items", 0);
        RewardDecision again = claims.Decide(0, 5, "room", "Chest/Chest Control", "Spawn Items", 0);
        Assert.True(first.First);
        Assert.True(again.Granted);
        Assert.False(again.First);
    }

    [Fact]
    public void The_same_object_in_another_room_is_another_object()
    {
        var claims = new RewardClaims();
        Assert.True(claims.Decide(0, 1, "Tutorial_01", Rock, "Hit", 4).Granted);
        Assert.True(claims.Decide(0, 2, "Crossroads_01", Rock, "Hit", 4).Granted);
    }

    [Fact]
    public void A_hit_is_paid_even_when_its_game_counted_another_players_swing_first()
    {
        var claims = new RewardClaims();
        Assert.Equal(5, claims.Decide(0, 1, "room", Rock, "Hit", 5).Number);
        // The other game's copy showed the swing too, and its lower count reached this game before its next hit.
        Assert.Equal(4, claims.Decide(0, 2, "room", Rock, "Hit", 3).Number);
        Assert.Equal(3, claims.Decide(0, 3, "room", Rock, "Hit", 2).Number);
    }
}
