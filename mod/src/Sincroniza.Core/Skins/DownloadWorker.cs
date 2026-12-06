using System;
using System.IO;

namespace Sincroniza.Core.Skins;

/// <summary>Downloads the next file of the queue into the cache; the download thread calls it in a loop.</summary>
public sealed class DownloadWorker
{
    private readonly DownloadQueue _queue;
    private readonly IFileTransport _transport;
    private readonly SkinCache _cache;
    private readonly Func<DateTime> _now;

    public DownloadWorker(DownloadQueue queue, IFileTransport transport, SkinCache cache, Func<DateTime> now)
    {
        _queue = queue;
        _transport = transport;
        _cache = cache;
        _now = now;
    }

    /// <returns>Whether a file was handled; false means the queue had nothing to serve yet.</returns>
    public bool Step()
    {
        string sha256 = _queue.Take(_now());
        if (sha256 == null) return false;
        if (_cache.Has(sha256))
        {
            _queue.Finish(sha256, DownloadOutcome.Stored);
            return true;
        }
        FileResponse response;
        try
        {
            response = _transport.Open(sha256);
        }
        catch (Exception)
        {
            response = FileResponse.Failed;
        }
        if (response.RetryAfter.HasValue)
        {
            TimeSpan wait = response.RetryAfter.Value > TimeSpan.Zero ? response.RetryAfter.Value : DownloadQueue.DefaultBackoff;
            _queue.Postpone(sha256, _now() + wait);
            return true;
        }
        _queue.Finish(sha256, Store(sha256, response.Content));
        return true;
    }

    private DownloadOutcome Store(string sha256, Stream content)
    {
        if (content == null) return DownloadOutcome.Failed;
        try
        {
            using (content)
                return _cache.Store(sha256, content) ? DownloadOutcome.Stored : DownloadOutcome.Mismatch;
        }
        catch (Exception)
        {
            return DownloadOutcome.Failed;
        }
    }
}
