using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;

namespace Sincroniza.Client.Skins;

/// <summary>
/// Ties the skins site to the game: it refreshes the catalog and downloads files on their own threads, and hands
/// the results to the game's thread in <see cref="Tick"/>, where the sheets and the menu use them.
/// </summary>
internal sealed class SkinLibrary : IVisualOwner, IDisposable
{
    private readonly SkinCache _cache;
    private readonly DownloadQueue _queue = new DownloadQueue();
    private readonly CatalogSource _source;
    private readonly DownloadThread _downloads;
    private readonly ILog _log;
    private CatalogState _arrived;
    private int _refreshing;

    public SkinLibrary(SkinCache cache, ILog log)
    {
        _cache = cache;
        _log = log;
        _source = new CatalogSource(new HttpCatalogTransport(log), cache, CatalogJson.Parse);
        _downloads = new DownloadThread(_queue, new DownloadWorker(_queue, new HttpFileTransport(), cache, () => DateTime.UtcNow), log);
        State = _source.Saved();
        Sheets = new VisualSheets(cache, log) { Catalog = State.Catalog };
        HudSheets = new VisualSheets(cache, log) { Catalog = State.Huds };
    }

    /// <summary>The knight skins this game can draw.</summary>
    public VisualSheets Sheets { get; }

    /// <summary>The HUDs this game can draw.</summary>
    public VisualSheets HudSheets { get; }

    public string Name => "skins";

    public string StateName => $"revision {State.Catalog.Revision}, {(State.Online ? "online" : "offline")}, {_queue.Waiting} waiting";

    /// <summary>The catalog and the cache are rebuilt from disk and the site, so nothing here needs discarding.</summary>
    public void Reset() { }

    /// <summary>The catalog in use; offline until the site answers.</summary>
    public CatalogState State { get; private set; }

    /// <summary>Whether a refresh has finished since the game started, so "offline" is an answer, not a wait.</summary>
    public bool Answered { get; private set; }

    /// <summary>Raised on the game's thread when a refresh finished, whatever the site answered.</summary>
    public event Action<CatalogState> CatalogChanged;

    /// <summary>Raised on the game's thread when downloads ended, with the digests that are now in the cache.</summary>
    public event Action<ICollection<string>> FilesArrived;

    /// <summary>Asks the site for the catalog again, unless a request is already on its way.</summary>
    public void Refresh()
    {
        if (Interlocked.CompareExchange(ref _refreshing, 1, 0) != 0) return;
        var thread = new Thread(() =>
        {
            try
            {
                CatalogState state = _source.Refresh();
                _log.Info(state.Online ? $"Skins catalog revision {state.Catalog.Revision}, {state.Catalog.Skins.Count} skins." : "Skins catalog: using the saved one; the site did not answer.");
                Volatile.Write(ref _arrived, state);
            }
            catch (Exception error)
            {
                _log.Error($"Skins catalog refresh failed: {error}");
                Volatile.Write(ref _arrived, new CatalogState(State.All, false));
            }
            finally
            {
                Interlocked.Exchange(ref _refreshing, 0);
            }
        })
        { IsBackground = true, Name = "Sincroniza skins catalog" };
        thread.Start();
    }

    public void Tick()
    {
        CatalogState arrived = Interlocked.Exchange(ref _arrived, null);
        if (arrived != null)
        {
            State = arrived;
            Answered = true;
            Sheets.Catalog = arrived.Catalog;
            Sheets.Forget(arrived.Catalog.Lists);
            HudSheets.Catalog = arrived.Huds;
            HudSheets.Forget(arrived.Huds.Lists);
            CatalogChanged?.Invoke(arrived);
        }
        IList<KeyValuePair<string, DownloadOutcome>> finished = _queue.DrainFinished();
        if (finished.Count == 0) return;
        foreach (KeyValuePair<string, DownloadOutcome> failed in finished.Where(download => download.Value != DownloadOutcome.Stored))
            _log.Warn($"Skin file {failed.Key} not downloaded: {failed.Value}.");
        Sheets.FilesChanged();
        HudSheets.FilesChanged();
        FilesArrived?.Invoke(finished.Where(download => download.Value == DownloadOutcome.Stored).Select(download => download.Key).ToList());
    }

    // Entry numbers are unique across kinds, so a knight or a HUD is found in the whole catalog.
    private CatalogVariant Find(SkinChoice choice) => State.All.Find(choice);

    /// <summary>Asks for the images of a skin or a HUD still missing.</summary>
    /// <returns>Whether any was missing.</returns>
    public bool Want(SkinChoice choice, DownloadPriority priority)
    {
        CatalogVariant variant = Find(choice);
        return variant != null && SkinFiles.Request(variant, _cache, _queue, priority);
    }

    /// <summary>The bytes still to download for a skin, for the request dialog.</summary>
    public long MissingBytes(SkinChoice choice)
    {
        CatalogVariant variant = Find(choice);
        return variant == null ? 0 : SkinFiles.MissingBytes(variant, _cache);
    }

    public bool IsDownloading(SkinChoice choice)
    {
        CatalogVariant variant = Find(choice);
        return variant != null && variant.Files.Any(file => _queue.IsPending(file.Sha256));
    }

    /// <summary>
    /// Fetches the preview in focus first and those around it next, and drops the waiting previews of rows the
    /// player has scrolled past. Only these previews, and those of skins in use, stay decoded.
    /// </summary>
    public void Browse(VisualSheets sheets, SkinChoice focused, IReadOnlyList<SkinChoice> around, ICollection<SkinChoice> inUse)
    {
        var wanted = new HashSet<string>();
        WantPreview(focused, DownloadPriority.FocusedPreview, wanted);
        foreach (SkinChoice choice in around) WantPreview(choice, DownloadPriority.NeighbourPreview, wanted);
        _queue.KeepPreviews(wanted);
        sheets.KeepPreviews(new HashSet<SkinChoice>(around.Concat(inUse)) { focused });
    }

    /// <summary>Whether a digest is the preview of a skin, for the menu to redraw when it arrives.</summary>
    public string PreviewOf(SkinChoice choice) => Find(choice)?.File(CatalogFile.Preview)?.Sha256;

    private void WantPreview(SkinChoice choice, DownloadPriority priority, HashSet<string> wanted)
    {
        string digest = PreviewOf(choice);
        if (digest == null) return;
        wanted.Add(digest);
        if (!_cache.Has(digest)) _queue.Want(digest, priority);
    }

    public void Dispose() => _downloads.Dispose();
}
