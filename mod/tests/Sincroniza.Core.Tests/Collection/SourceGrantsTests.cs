using System;
using Sincroniza.Core.Collection;
using Xunit;

namespace Sincroniza.Core.Tests.Collection;

public class SourceGrantsTests
{
    [Fact]
    public void A_free_source_goes_to_the_first_requester()
    {
        var grants = new SourceGrants();
        Assert.Equal(GrantReply.First, grants.Request("Crossroads_09", "Heart Piece", "a", false));
    }

    [Fact]
    public void A_second_player_asking_for_the_same_source_is_denied()
    {
        var grants = new SourceGrants();
        grants.Request("Crossroads_09", "Heart Piece", "a", false);
        Assert.Equal(GrantReply.Denied, grants.Request("Crossroads_09", "Heart Piece", "b", false));
    }

    [Fact]
    public void The_owner_asking_again_is_granted_again_without_a_new_take()
    {
        var grants = new SourceGrants();
        grants.Request("Crossroads_09", "Heart Piece", "a", false);
        Assert.Equal(GrantReply.Repeated, grants.Request("Crossroads_09", "Heart Piece", "a", true));
    }

    [Fact]
    public void A_source_taken_in_a_past_session_is_denied_to_everyone()
    {
        var grants = new SourceGrants();
        Assert.Equal(GrantReply.Denied, grants.Request("Crossroads_09", "Heart Piece", "a", true));
        Assert.Equal(GrantReply.Denied, grants.Request("Crossroads_09", "Heart Piece", "b", true));
    }

    [Fact]
    public void Sources_are_told_apart_by_room_and_name()
    {
        var grants = new SourceGrants();
        grants.Request("Crossroads_09", "Heart Piece", "a", false);
        Assert.Equal(GrantReply.First, grants.Request("Crossroads_13", "Heart Piece", "b", false));
        Assert.Equal(GrantReply.First, grants.Request("Crossroads_09", "Shiny Item", "b", false));
    }

    [Fact]
    public void A_request_without_room_source_or_requester_is_rejected()
    {
        var grants = new SourceGrants();
        Assert.Throws<ArgumentException>(() => grants.Request("", "Heart Piece", "a", false));
        Assert.Throws<ArgumentException>(() => grants.Request("room", null, "a", false));
        Assert.Throws<ArgumentException>(() => grants.Request("room", "Heart Piece", "", false));
    }
}
