using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Skins;

/// <summary>
/// The files waiting to be downloaded, served one at a time by priority and, within a priority, in the order
/// they were asked for. Safe to use from the game's thread and the download thread at once.
/// </summary>
public sealed class DownloadQueue
{
    /// <summary>The wait used when the site asks for one without saying how long.</summary>
    public static readonly TimeSpan DefaultBackoff = TimeSpan.FromSeconds(10);

    private readonly object _gate = new object();
    private readonly List<Request> _waiting = new List<Request>();
    private readonly List<KeyValuePair<string, DownloadOutcome>> _finished = new List<KeyValuePair<string, DownloadOutcome>>();
    private Request _running;
    private DateTime _pausedUntil = DateTime.MinValue;
    private long _order;

    /// <summary>Raised, on the asking thread, when a request is added, so an idle download thread can wake.</summary>
    public event Action Added;

    private sealed class Request
    {
        public string Sha256;
        public DownloadPriority Priority;
        public long Order;
    }

    /// <summary>Asks for a file; asking again for one already waiting only raises its priority.</summary>
    public void Want(string sha256, DownloadPriority priority)
    {
        lock (_gate)
        {
            if (_running?.Sha256 == sha256) return;
            Request waiting = _waiting.FirstOrDefault(request => request.Sha256 == sha256);
            if (waiting != null)
            {
                if (priority < waiting.Priority) waiting.Priority = priority;
                return;
            }
            _waiting.Add(new Request { Sha256 = sha256, Priority = priority, Order = _order++ });
        }
        Added?.Invoke();
    }

    /// <summary>
    /// Drops the waiting previews except those named, so previews of entries the player scrolled past are not
    /// downloaded. Files also wanted as a skin keep their place, since they waited under a skin priority.
    /// </summary>
    public void KeepPreviews(ISet<string> wanted)
    {
        lock (_gate)
            _waiting.RemoveAll(request => IsPreview(request.Priority) && !wanted.Contains(request.Sha256));
    }

    public bool IsPending(string sha256)
    {
        lock (_gate)
            return _running?.Sha256 == sha256 || _waiting.Any(request => request.Sha256 == sha256);
    }

    public int Waiting
    {
        get
        {
            lock (_gate)
                return _waiting.Count;
        }
    }

    /// <summary>Takes the next file to download, or null when none is waiting or the site asked to wait.</summary>
    public string Take(DateTime now)
    {
        lock (_gate)
        {
            if (_running != null || now < _pausedUntil || _waiting.Count == 0) return null;
            _running = _waiting.OrderBy(request => request.Priority).ThenBy(request => request.Order).First();
            _waiting.Remove(_running);
            return _running.Sha256;
        }
    }

    /// <summary>Records how the file taken last ended.</summary>
    public void Finish(string sha256, DownloadOutcome outcome)
    {
        lock (_gate)
        {
            if (_running?.Sha256 != sha256) return;
            _running = null;
            _finished.Add(new KeyValuePair<string, DownloadOutcome>(sha256, outcome));
        }
    }

    /// <summary>Puts the file taken last back in its place and stops serving until the site's wait is over.</summary>
    public void Postpone(string sha256, DateTime until)
    {
        lock (_gate)
        {
            if (_running?.Sha256 != sha256) return;
            _waiting.Add(_running);
            _running = null;
            if (until > _pausedUntil) _pausedUntil = until;
        }
    }

    /// <summary>The downloads that ended since the last call, for the game's thread to act on.</summary>
    public IList<KeyValuePair<string, DownloadOutcome>> DrainFinished()
    {
        lock (_gate)
        {
            var finished = _finished.ToList();
            _finished.Clear();
            return finished;
        }
    }

    private static bool IsPreview(DownloadPriority priority) =>
        priority == DownloadPriority.FocusedPreview || priority == DownloadPriority.NeighbourPreview;
}
