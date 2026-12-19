using Sincroniza.Core.Bosses.Targeting;
using Xunit;

namespace Sincroniza.Core.Tests.Bosses.Targeting;

public class StickyTargetTests
{
    private static TargetCandidate Player(int id, double x) =>
        new TargetCandidate { Id = id, X = x, Y = 0, Alive = true, Present = true };

    [Fact]
    public void Chooses_the_nearest_without_a_current_target()
    {
        Assert.Equal(2, StickyTarget.Choose(0, 0, new[] { Player(1, 10), Player(2, 6) }, null));
    }

    [Fact]
    public void Keeps_the_current_target_when_another_player_is_only_slightly_nearer()
    {
        Assert.Equal(1, StickyTarget.Choose(0, 0, new[] { Player(1, 10), Player(2, 8) }, 1));
    }

    [Fact]
    public void Switches_when_another_player_is_clearly_nearer()
    {
        Assert.Equal(2, StickyTarget.Choose(0, 0, new[] { Player(1, 10), Player(2, 6) }, 1));
    }

    [Fact]
    public void Keeps_the_current_target_when_the_gap_is_below_the_minimum_even_at_short_range()
    {
        // 1 is less than 70% of 2.5, but only 1.5 units nearer.
        Assert.Equal(1, StickyTarget.Choose(0, 0, new[] { Player(1, 2.5), Player(2, 1) }, 1));
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void Leaves_a_current_target_that_died_left_or_is_spectating(bool alive, bool present, bool spectating)
    {
        TargetCandidate current = Player(1, 1);
        current.Alive = alive;
        current.Present = present;
        current.Spectating = spectating;
        Assert.Equal(2, StickyTarget.Choose(0, 0, new[] { current, Player(2, 9) }, 1));
    }

    [Fact]
    public void Chooses_the_nearest_when_the_current_target_is_no_longer_a_candidate()
    {
        Assert.Equal(2, StickyTarget.Choose(0, 0, new[] { Player(2, 9), Player(3, 12) }, 1));
    }

    [Fact]
    public void Returns_no_target_without_an_eligible_player()
    {
        Assert.Null(StickyTarget.Choose(0, 0, new TargetCandidate[0], 1));
    }
}
