using System;
using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Skins;
using Xunit;

namespace Sincroniza.Core.Tests.Skins;

public class DownloadQueueTests
{
    private static readonly DateTime Now = new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);

    private static List<string> Drain(DownloadQueue queue)
    {
        var served = new List<string>();
        for (string next = queue.Take(Now); next != null; next = queue.Take(Now))
        {
            served.Add(next);
            queue.Finish(next, DownloadOutcome.Stored);
        }
        return served;
    }

    [Fact]
    public void Files_are_served_by_priority_and_then_in_the_order_asked()
    {
        var queue = new DownloadQueue();
        queue.Want("other", DownloadPriority.OtherPlayers);
        queue.Want("neighbour", DownloadPriority.NeighbourPreview);
        queue.Want("own-1", DownloadPriority.OwnSkin);
        queue.Want("focus", DownloadPriority.FocusedPreview);
        queue.Want("own-2", DownloadPriority.OwnSkin);
        Assert.Equal(new[] { "focus", "own-1", "own-2", "neighbour", "other" }, Drain(queue));
    }

    [Fact]
    public void Only_one_file_is_served_at_a_time()
    {
        var queue = new DownloadQueue();
        queue.Want("a", DownloadPriority.OwnSkin);
        queue.Want("b", DownloadPriority.OwnSkin);
        Assert.Equal("a", queue.Take(Now));
        Assert.Null(queue.Take(Now));
        queue.Finish("a", DownloadOutcome.Stored);
        Assert.Equal("b", queue.Take(Now));
    }

    [Fact]
    public void Asking_again_raises_the_priority_without_adding_a_second_request()
    {
        var queue = new DownloadQueue();
        queue.Want("first", DownloadPriority.OwnSkin);
        queue.Want("shared", DownloadPriority.OtherPlayers);
        queue.Want("shared", DownloadPriority.FocusedPreview);
        queue.Want("shared", DownloadPriority.OtherPlayers);
        Assert.Equal(new[] { "shared", "first" }, Drain(queue));
    }

    [Fact]
    public void A_file_being_downloaded_is_not_asked_for_twice()
    {
        var queue = new DownloadQueue();
        queue.Want("a", DownloadPriority.OwnSkin);
        queue.Take(Now);
        queue.Want("a", DownloadPriority.OwnSkin);
        Assert.Equal(0, queue.Waiting);
        Assert.True(queue.IsPending("a"));
    }

    [Fact]
    public void Previews_the_player_scrolled_past_are_dropped_but_skins_stay()
    {
        var queue = new DownloadQueue();
        queue.Want("old-preview", DownloadPriority.NeighbourPreview);
        queue.Want("old-focus", DownloadPriority.FocusedPreview);
        queue.Want("kept-preview", DownloadPriority.NeighbourPreview);
        queue.Want("own", DownloadPriority.OwnSkin);
        queue.Want("other", DownloadPriority.OtherPlayers);
        queue.KeepPreviews(new HashSet<string> { "kept-preview" });
        Assert.Equal(new[] { "own", "kept-preview", "other" }, Drain(queue));
    }

    [Fact]
    public void A_postponed_file_keeps_its_place_and_nothing_is_served_until_the_wait_is_over()
    {
        var queue = new DownloadQueue();
        queue.Want("a", DownloadPriority.OwnSkin);
        queue.Want("b", DownloadPriority.OtherPlayers);
        queue.Postpone(queue.Take(Now), Now.AddSeconds(30));
        Assert.Null(queue.Take(Now.AddSeconds(29)));
        Assert.Equal("a", queue.Take(Now.AddSeconds(30)));
    }

    [Fact]
    public void Finished_downloads_are_reported_once()
    {
        var queue = new DownloadQueue();
        queue.Want("a", DownloadPriority.OwnSkin);
        queue.Finish(queue.Take(Now), DownloadOutcome.Mismatch);
        KeyValuePair<string, DownloadOutcome> finished = Assert.Single(queue.DrainFinished());
        Assert.Equal("a", finished.Key);
        Assert.Equal(DownloadOutcome.Mismatch, finished.Value);
        Assert.Empty(queue.DrainFinished());
    }

    [Fact]
    public void Asking_for_a_file_wakes_the_download_thread()
    {
        var queue = new DownloadQueue();
        int wakes = 0;
        queue.Added += () => wakes++;
        queue.Want("a", DownloadPriority.OwnSkin);
        queue.Want("a", DownloadPriority.FocusedPreview);
        Assert.Equal(1, wakes);
        Assert.Single(Drain(queue));
    }
}
