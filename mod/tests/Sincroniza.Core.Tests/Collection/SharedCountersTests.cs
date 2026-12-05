using System;
using Sincroniza.Core.Collection;
using Xunit;

namespace Sincroniza.Core.Tests.Collection;

public class SharedCountersTests
{
    private static SharedCounters Counters(int heartPieces = 0, int vesselFragments = 0, int grubs = 0, int rewards = 0) =>
        new SharedCounters(new CounterValues
        {
            HeartPieces = heartPieces,
            MaxHealthBase = 5,
            VesselFragments = vesselFragments,
            MPReserveMax = 0,
            GrubsCollected = grubs,
            GrubRewards = rewards,
        });

    [Fact]
    public void Two_shards_from_two_copies_both_count()
    {
        SharedCounters counters = Counters();
        counters.Apply("Crossroads_09/Heart Piece", CounterOperation.MaskShard);
        CounterResult second = counters.Apply("Crossroads_13/Heart Piece", CounterOperation.MaskShard);
        Assert.Equal(1, second.Before.HeartPieces);
        Assert.Equal(2, counters.Current.HeartPieces);
        Assert.Equal(2u, counters.Version);
    }

    [Fact]
    public void The_fourth_shard_makes_one_mask_and_the_next_starts_over()
    {
        SharedCounters counters = Counters(heartPieces: 3);
        CounterResult fourth = counters.Apply("a", CounterOperation.MaskShard);
        Assert.Equal(3, fourth.Before.HeartPieces);
        Assert.Equal(5, fourth.Before.MaxHealthBase);
        Assert.Equal(0, counters.Current.HeartPieces);
        Assert.Equal(6, counters.Current.MaxHealthBase);

        CounterResult fifth = counters.Apply("b", CounterOperation.MaskShard);
        Assert.Equal(0, fifth.Before.HeartPieces);
        Assert.Equal(1, counters.Current.HeartPieces);
        Assert.Equal(6, counters.Current.MaxHealthBase);
    }

    [Fact]
    public void The_third_fragment_makes_one_vessel()
    {
        SharedCounters counters = Counters(vesselFragments: 2);
        counters.Apply("a", CounterOperation.VesselFragment);
        Assert.Equal(0, counters.Current.VesselFragments);
        Assert.Equal(33, counters.Current.MPReserveMax);
    }

    [Fact]
    public void A_repeated_gain_returns_the_first_answer_and_changes_nothing()
    {
        SharedCounters counters = Counters();
        CounterResult first = counters.Apply("Crossroads_03/Grub Bottle", CounterOperation.Grub);
        CounterResult again = counters.Apply("Crossroads_03/Grub Bottle", CounterOperation.Grub);
        Assert.Same(first, again);
        Assert.Equal(1, counters.Current.GrubsCollected);
        Assert.Equal(1u, counters.Version);
    }

    [Fact]
    public void Rewards_are_given_only_while_grubs_outnumber_them()
    {
        SharedCounters counters = Counters(grubs: 2, rewards: 1);
        CounterResult given = counters.Apply("p1/1", CounterOperation.GrubReward);
        Assert.True(given.Accepted);
        Assert.Equal(1, given.Before.GrubRewards);

        CounterResult refused = counters.Apply("p2/1", CounterOperation.GrubReward);
        Assert.False(refused.Accepted);
        Assert.Equal(2, counters.Current.GrubRewards);
        Assert.Equal(1u, counters.Version);
    }

    [Fact]
    public void Two_copies_at_the_grub_father_never_pass_the_grubs()
    {
        SharedCounters counters = Counters(grubs: 5);
        int given = 0;
        for (int i = 0; i < 20; i++)
        {
            if (counters.Apply($"{(i % 2 == 0 ? "a" : "b")}/{i}", CounterOperation.GrubReward).Accepted) given++;
        }
        Assert.Equal(5, given);
        Assert.Equal(5, counters.Current.GrubRewards);
    }

    [Fact]
    public void The_values_handed_out_are_copies()
    {
        SharedCounters counters = Counters();
        counters.Current.HeartPieces = 99;
        counters.Apply("a", CounterOperation.MaskShard).Before.HeartPieces = 99;
        Assert.Equal(1, counters.Current.HeartPieces);
    }

    [Fact]
    public void A_gain_without_identifier_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => Counters().Apply("", CounterOperation.Grub));
    }

    [Fact]
    public void Two_relics_gained_together_both_count()
    {
        SharedCounters counters = Counters();
        counters.Apply("Fungus2_20/Shiny Item", new CounterChange(CounterOperation.Gain, CounterField.Trinket1));
        CounterResult second = counters.Apply("Deepnest_44/Shiny Item", new CounterChange(CounterOperation.Gain, CounterField.Trinket1));
        Assert.Equal(1, second.Before[CounterField.Trinket1]);
        Assert.Equal(2, counters.Current[CounterField.Trinket1]);
    }

    [Fact]
    public void The_last_key_opens_one_door_only()
    {
        SharedCounters counters = Counters();
        counters.Apply("key", new CounterChange(CounterOperation.Gain, CounterField.SimpleKeys));
        CounterResult first = counters.Apply("Ruins2_04/Inspect", new CounterChange(CounterOperation.Spend, CounterField.SimpleKeys));
        CounterResult second = counters.Apply("Ruins1_05b/Waterways Machine", new CounterChange(CounterOperation.Spend, CounterField.SimpleKeys));
        Assert.True(first.Accepted);
        Assert.Equal(1, first.Before[CounterField.SimpleKeys]);
        Assert.False(second.Accepted);
        Assert.Equal(0, counters.Current[CounterField.SimpleKeys]);
        Assert.Equal(2u, counters.Version);
    }

    [Fact]
    public void A_spend_takes_its_whole_amount_or_nothing()
    {
        SharedCounters counters = Counters();
        counters.Apply("ore", new CounterChange(CounterOperation.Gain, CounterField.Ore, 2));
        Assert.False(counters.Apply("smith", new CounterChange(CounterOperation.Spend, CounterField.Ore, 3)).Accepted);
        Assert.Equal(2, counters.Current[CounterField.Ore]);
        Assert.True(counters.Apply("smith again", new CounterChange(CounterOperation.Spend, CounterField.Ore, 2)).Accepted);
        Assert.Equal(0, counters.Current[CounterField.Ore]);
    }

    [Fact]
    public void A_sale_moves_one_relic_from_held_to_sold()
    {
        SharedCounters counters = Counters();
        counters.Apply("relic", new CounterChange(CounterOperation.Gain, CounterField.Trinket3));
        CounterResult sale = counters.Apply("p1/sale", new CounterChange(CounterOperation.RelicSale, CounterField.Trinket3));
        CounterResult again = counters.Apply("p2/sale", new CounterChange(CounterOperation.RelicSale, CounterField.Trinket3));
        Assert.True(sale.Accepted);
        Assert.False(again.Accepted);
        Assert.Equal(0, counters.Current[CounterField.Trinket3]);
        Assert.Equal(1, counters.Current[CounterField.SoldTrinket3]);
    }

    [Fact]
    public void Only_relics_can_be_sold()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Counters().Apply("x", new CounterChange(CounterOperation.RelicSale, CounterField.SimpleKeys)));
    }

    [Theory]
    [InlineData(CounterField.MPReserveMax, "MPReserveMax")]
    [InlineData(CounterField.SoldTrinket2, "soldTrinket2")]
    [InlineData(CounterField.CharmSlots, "charmSlots")]
    public void Counters_carry_the_game_save_names(CounterField field, string name)
    {
        Assert.Equal(name, CounterValues.SaveName(field));
        Assert.True(CounterValues.TryParse(name, out CounterField parsed));
        Assert.Equal(field, parsed);
    }

    [Fact]
    public void A_door_refused_for_want_of_a_key_opens_once_a_key_is_found()
    {
        SharedCounters counters = Counters();
        var open = new CounterChange(CounterOperation.Spend, CounterField.SimpleKeys);
        Assert.False(counters.Apply("world/Ruins1_05b/Waterways Machine/Activate", open).Accepted);
        counters.Apply("key", new CounterChange(CounterOperation.Gain, CounterField.SimpleKeys));
        Assert.True(counters.Apply("world/Ruins1_05b/Waterways Machine/Activate", open).Accepted);
        Assert.Equal(0, counters.Current[CounterField.SimpleKeys]);
    }
}
