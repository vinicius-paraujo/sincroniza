using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Barrier;
using Xunit;

namespace Sincroniza.Core.Tests.Barrier;

public sealed class WaitingMasksTests
{
    [Fact]
    public void The_waiting_players_come_first_full_and_the_others_follow_empty()
    {
        IReadOnlyList<MaskOwner> masks = WaitingMasks.Order(new ushort[] { 9, 4 }, new HashSet<ushort> { 4, 7, 2 }, 4, localWaiting: true, out int filled);
        Assert.Equal(2, filled);
        Assert.Equal(new[] { "Local", "Remote 4", "Remote 2", "Remote 7" }, masks.Select(Describe));
    }

    [Fact]
    public void The_local_player_waits_before_the_server_counted_it()
    {
        IReadOnlyList<MaskOwner> masks = WaitingMasks.Order(new ushort[0], new HashSet<ushort> { 3 }, 2, localWaiting: true, out int filled);
        Assert.Equal(1, filled);
        Assert.Equal(new[] { "Local", "Remote 3" }, masks.Select(Describe));
    }

    [Fact]
    public void Players_the_server_counts_but_this_copy_does_not_know_keep_the_games_mask()
    {
        IReadOnlyList<MaskOwner> masks = WaitingMasks.Order(new ushort[] { 1 }, new HashSet<ushort>(), 3, localWaiting: true, out int filled);
        Assert.Equal(1, filled);
        Assert.Equal(new[] { "Local", "Unknown", "Unknown" }, masks.Select(Describe));
    }

    [Fact]
    public void A_waiting_player_is_never_left_out_when_the_count_lags()
    {
        IReadOnlyList<MaskOwner> masks = WaitingMasks.Order(new ushort[] { 1, 5, 6 }, new HashSet<ushort> { 5, 6 }, 2, localWaiting: true, out int filled);
        Assert.Equal(3, filled);
        Assert.Equal(3, masks.Count);
    }

    private static string Describe(MaskOwner owner) => owner.Kind == MaskOwnerKind.Remote ? "Remote " + owner.Player : owner.Kind.ToString();
}
