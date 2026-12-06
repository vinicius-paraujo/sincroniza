using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Sincroniza.Core.Skins;
using Xunit;
using static Sincroniza.Core.Tests.Skins.CatalogSamples;

namespace Sincroniza.Core.Tests.Skins;

public sealed class DownloadWorkerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sincroniza-worker-" + Guid.NewGuid().ToString("N"));
    private readonly DownloadQueue _queue = new DownloadQueue();
    private readonly Site _site = new Site();
    private readonly SkinCache _cache;
    private readonly DownloadWorker _worker;
    private DateTime _now = new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);

    public DownloadWorkerTests()
    {
        _cache = new SkinCache(_root);
        _worker = new DownloadWorker(_queue, _site, _cache, () => _now);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private sealed class Site : IFileTransport
    {
        public Dictionary<string, Func<FileResponse>> Answers { get; } = new Dictionary<string, Func<FileResponse>>();
        public List<string> Asked { get; } = new List<string>();

        public FileResponse Open(string sha256)
        {
            Asked.Add(sha256);
            return Answers.TryGetValue(sha256, out Func<FileResponse> answer) ? answer() : FileResponse.Failed;
        }
    }

    private static FileResponse Body(string text) => FileResponse.Sent(new MemoryStream(Encoding.UTF8.GetBytes(text)));

    private DownloadOutcome Outcome(string sha256) => _queue.DrainFinished().Single(finished => finished.Key == sha256).Value;

    [Fact]
    public void A_file_with_the_right_digest_ends_in_the_cache()
    {
        string digest = Digest("knight");
        _site.Answers[digest] = () => Body("knight");
        _queue.Want(digest, DownloadPriority.OwnSkin);
        Assert.True(_worker.Step());
        Assert.Equal(DownloadOutcome.Stored, Outcome(digest));
        Assert.True(_cache.Has(digest));
    }

    [Fact]
    public void A_file_with_another_digest_is_reported_and_not_kept()
    {
        string digest = Digest("knight");
        _site.Answers[digest] = () => Body("tampered");
        _queue.Want(digest, DownloadPriority.OwnSkin);
        _worker.Step();
        Assert.Equal(DownloadOutcome.Mismatch, Outcome(digest));
        Assert.False(_cache.Has(digest));
    }

    [Fact]
    public void A_failed_or_throwing_request_is_reported_as_failed()
    {
        string unreachable = Digest("a");
        string throwing = Digest("b");
        _site.Answers[throwing] = () => throw new IOException("reset");
        _queue.Want(unreachable, DownloadPriority.OwnSkin);
        _queue.Want(throwing, DownloadPriority.OwnSkin);
        _worker.Step();
        _worker.Step();
        IList<KeyValuePair<string, DownloadOutcome>> finished = _queue.DrainFinished();
        Assert.All(finished, outcome => Assert.Equal(DownloadOutcome.Failed, outcome.Value));
        Assert.Equal(2, finished.Count);
    }

    [Fact]
    public void A_file_already_in_the_cache_is_not_downloaded_again()
    {
        string digest = Digest("knight");
        _cache.Store(digest, new MemoryStream(Encoding.UTF8.GetBytes("knight")));
        _queue.Want(digest, DownloadPriority.OwnSkin);
        _worker.Step();
        Assert.Empty(_site.Asked);
        Assert.Equal(DownloadOutcome.Stored, Outcome(digest));
    }

    [Fact]
    public void A_429_answer_pauses_the_queue_for_the_time_the_site_asked_and_retries_the_file()
    {
        string digest = Digest("knight");
        int calls = 0;
        _site.Answers[digest] = () => ++calls == 1 ? FileResponse.TooMany(TimeSpan.FromSeconds(20)) : Body("knight");
        _queue.Want(digest, DownloadPriority.OwnSkin);
        _worker.Step();
        Assert.False(_worker.Step());
        _now = _now.AddSeconds(20);
        Assert.True(_worker.Step());
        Assert.Equal(DownloadOutcome.Stored, Outcome(digest));
    }

    [Fact]
    public void A_429_answer_without_a_wait_uses_the_default_backoff()
    {
        string digest = Digest("knight");
        _site.Answers[digest] = () => FileResponse.TooMany(TimeSpan.Zero);
        _queue.Want(digest, DownloadPriority.OwnSkin);
        _worker.Step();
        _now = _now + DownloadQueue.DefaultBackoff - TimeSpan.FromSeconds(1);
        Assert.False(_worker.Step());
    }

    [Fact]
    public void Nothing_waiting_means_no_work()
    {
        Assert.False(_worker.Step());
    }
}
