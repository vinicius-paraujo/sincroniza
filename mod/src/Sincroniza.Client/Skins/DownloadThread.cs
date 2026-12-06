using System;
using System.Threading;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Skins;

namespace Sincroniza.Client.Skins;

/// <summary>
/// The one thread that downloads skin images, so the game never waits on the network. It sleeps while the
/// queue is empty and wakes when a file is asked for, or after a short wait when the site asked to slow down.
/// </summary>
internal sealed class DownloadThread : IDisposable
{
    private static readonly TimeSpan IdleWait = TimeSpan.FromSeconds(1);

    private readonly DownloadQueue _queue;
    private readonly DownloadWorker _worker;
    private readonly ILog _log;
    private readonly AutoResetEvent _wake = new AutoResetEvent(false);
    private readonly Thread _thread;
    private volatile bool _stopping;

    public DownloadThread(DownloadQueue queue, DownloadWorker worker, ILog log)
    {
        _queue = queue;
        _worker = worker;
        _log = log;
        _queue.Added += Wake;
        _thread = new Thread(Run) { IsBackground = true, Name = "Sincroniza skin downloads" };
        _thread.Start();
    }

    private void Wake() => _wake.Set();

    private void Run()
    {
        while (!_stopping)
        {
            try
            {
                if (!_worker.Step()) _wake.WaitOne(IdleWait);
            }
            catch (ThreadAbortException)
            {
                // The runtime aborts background threads when the game closes; nothing is lost.
                return;
            }
            catch (Exception error)
            {
                // The worker reports every download's end itself; reaching here means a bug, not a bad download.
                _log.Error($"Skin download thread failed; continuing: {error}");
                _wake.WaitOne(IdleWait);
            }
        }
    }

    public void Dispose()
    {
        _stopping = true;
        _queue.Added -= Wake;
        _wake.Set();
    }
}
