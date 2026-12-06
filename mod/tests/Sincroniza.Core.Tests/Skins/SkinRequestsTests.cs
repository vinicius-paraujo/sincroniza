using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using Xunit;

namespace Sincroniza.Core.Tests.Skins;

public class SkinRequestsTests
{
    private static readonly SkinChoice Blue = new SkinChoice(3, 1);
    private static readonly SkinChoice Brown = new SkinChoice(3, 2);
    private static readonly SkinChoice Withdrawn = new SkinChoice(40, 1);
    private readonly HashSet<SkinChoice> _available = new HashSet<SkinChoice>();
    private readonly SkinRequests _requests = new SkinRequests();

    private static KeyValuePair<ushort, SkinChoice> Wears(ushort player, SkinChoice skin) => new KeyValuePair<ushort, SkinChoice>(player, skin);

    private IReadOnlyList<SkinChoice> Observe(bool automatic, params KeyValuePair<ushort, SkinChoice>[] remote) =>
        _requests.Observe(remote, _available.Contains, skin => skin != Withdrawn, automatic);

    [Fact]
    public void With_automatic_downloads_every_missing_listed_skin_is_fetched_once_and_nothing_waits()
    {
        IReadOnlyList<SkinChoice> fetch = Observe(true, Wears(1, Blue), Wears(2, Blue), Wears(3, Brown), Wears(4, SkinChoice.Default), Wears(5, Withdrawn));
        Assert.Equal(new[] { Blue, Brown }, fetch);
        Assert.Empty(_requests.Pending);
        Assert.False(_requests.ShouldAnnounce);
    }

    [Fact]
    public void Without_automatic_downloads_the_missing_skins_wait_and_are_announced_once()
    {
        Assert.Empty(Observe(false, Wears(1, Blue), Wears(2, SkinChoice.Default)));
        Assert.Equal(new[] { Wears(1, Blue) }, _requests.Pending);
        Assert.True(_requests.ShouldAnnounce);
        _requests.Announced();
        Observe(false, Wears(1, Blue));
        Assert.False(_requests.ShouldAnnounce);
    }

    [Fact]
    public void A_new_request_is_announced_again_and_merged_with_the_waiting_ones()
    {
        Observe(false, Wears(1, Blue));
        _requests.Announced();
        Observe(false, Wears(1, Blue), Wears(2, Brown));
        Assert.True(_requests.ShouldAnnounce);
        Assert.Equal(2, _requests.Pending.Count);
    }

    [Fact]
    public void A_player_who_changes_skin_again_is_announced_again()
    {
        Observe(false, Wears(1, Blue));
        _requests.Announced();
        Observe(false, Wears(1, Brown));
        Assert.True(_requests.ShouldAnnounce);
    }

    [Fact]
    public void A_skin_already_downloaded_or_downloading_asks_nothing()
    {
        _available.Add(Blue);
        Observe(false, Wears(1, Blue));
        Assert.Empty(_requests.Pending);
    }

    [Fact]
    public void Accepting_downloads_every_waiting_skin_once()
    {
        Observe(false, Wears(1, Blue), Wears(2, Blue), Wears(3, Brown));
        Assert.Equal(new[] { Blue, Brown }, _requests.Accept().OrderBy(skin => skin.Variant));
        Assert.Empty(_requests.Pending);
    }

    [Fact]
    public void A_refused_skin_is_not_asked_again_until_the_session_ends()
    {
        Observe(false, Wears(1, Blue));
        _requests.Decline();
        Observe(false, Wears(1, Blue), Wears(2, Blue));
        Assert.Empty(_requests.Pending);
        Assert.True(_requests.IsDeclined(Blue));
        Observe(false, Wears(1, Brown));
        Assert.Equal(new[] { Wears(1, Brown) }, _requests.Pending);
        _requests.Reset();
        Observe(false, Wears(1, Blue));
        Assert.Single(_requests.Pending);
    }

    [Fact]
    public void A_player_who_leaves_takes_the_request_along()
    {
        Observe(false, Wears(1, Blue));
        Observe(false);
        Assert.Empty(_requests.Pending);
        Assert.False(_requests.ShouldAnnounce);
    }
}
