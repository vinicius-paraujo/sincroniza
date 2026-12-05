using System;
using Sincroniza.Core.Collection;
using Xunit;

namespace Sincroniza.Core.Tests.Collection;

public class PendingSourcesTests
{
    private static readonly DateTime Start = new DateTime(2026, 12, 5);
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    [Fact]
    public void A_granted_request_applies_the_pickup()
    {
        var pending = new PendingSources(Deadline);
        pending.Ask("room", "Heart Piece", Start);
        Assert.Equal(SourceOutcome.Apply, pending.Answer("room", "Heart Piece", true));
        Assert.False(pending.IsWaiting("room", "Heart Piece"));
    }

    [Fact]
    public void A_denied_request_removes_the_item()
    {
        var pending = new PendingSources(Deadline);
        pending.Ask("room", "Heart Piece", Start);
        Assert.Equal(SourceOutcome.Remove, pending.Answer("room", "Heart Piece", false));
    }

    [Fact]
    public void An_answer_nobody_waits_for_is_ignored()
    {
        var pending = new PendingSources(Deadline);
        Assert.Equal(SourceOutcome.Ignore, pending.Answer("room", "Heart Piece", true));
    }

    [Fact]
    public void A_source_taken_elsewhere_while_waiting_is_left_to_the_answer()
    {
        var pending = new PendingSources(Deadline);
        pending.Ask("room", "Heart Piece", Start);
        Assert.Equal(SourceOutcome.Ignore, pending.Taken("room", "Heart Piece"));
        Assert.True(pending.IsWaiting("room", "Heart Piece"));
    }

    [Fact]
    public void A_source_taken_elsewhere_is_removed_when_not_waiting()
    {
        var pending = new PendingSources(Deadline);
        Assert.Equal(SourceOutcome.Remove, pending.Taken("room", "Shiny Item"));
    }

    [Fact]
    public void An_unanswered_request_expires_at_the_deadline_and_a_late_answer_is_ignored()
    {
        var pending = new PendingSources(Deadline);
        pending.Ask("room", "Heart Piece", Start);
        Assert.Empty(pending.Expire(Start + TimeSpan.FromSeconds(4.9)));
        Assert.Equal(new[] { ("room", "Heart Piece") }, pending.Expire(Start + Deadline));
        Assert.Equal(SourceOutcome.Ignore, pending.Answer("room", "Heart Piece", true));
    }

    [Fact]
    public void Dropping_the_connection_abandons_every_request()
    {
        var pending = new PendingSources(Deadline);
        pending.Ask("room", "Heart Piece", Start);
        pending.Ask("room", "Grub Bottle", Start);
        Assert.Equal(2, pending.Abandon().Count);
        Assert.False(pending.IsWaiting("room", "Grub Bottle"));
    }
}
