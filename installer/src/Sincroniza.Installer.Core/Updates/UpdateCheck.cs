using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Platform;

namespace Sincroniza.Installer.Core.Updates;

public enum UpdateCheckOutcome
{
    NewVersion,
    UpToDate,

    /// <summary>GitHub could not be reached or gave an answer that is not a list of releases.</summary>
    NoAnswer
}

public sealed class UpdateCheckResult
{
    public UpdateCheckResult(UpdateCheckOutcome outcome, AvailableRelease release = null)
    {
        Outcome = outcome;
        Release = release;
    }

    public UpdateCheckOutcome Outcome { get; }

    /// <summary>The release to offer, only when the outcome is a new version.</summary>
    public AvailableRelease Release { get; }
}

/// <summary>
/// Asks GitHub for the releases and compares the newest with the installer's own version. It only reads, so it runs
/// on every opening without asking; a failure is logged and never stops the installer.
/// </summary>
public sealed class UpdateCheck
{
    private readonly IDownloader _downloader;
    private readonly UpdateSource _source;
    private readonly InstallLog _log;

    public UpdateCheck(IDownloader downloader, UpdateSource source, InstallLog log)
    {
        _downloader = downloader;
        _source = source;
        _log = log;
    }

    public async Task<UpdateCheckResult> RunAsync(ReleaseVersion current)
    {
        _log.Read(_source.ReleasesApi, new Message("log.update.checking", current));
        AvailableRelease newest;
        try
        {
            string json = await _downloader.ReadTextAsync(_source.ReleasesApi).ConfigureAwait(false);
            newest = ReleaseFeed.Newest(ReleaseFeed.Parse(json, _source));
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is IOException
                                   || ex is FormatException)
        {
            _log.Error(_source.ReleasesApi, new Message("log.update.noAnswer", ex.Message));
            return new UpdateCheckResult(UpdateCheckOutcome.NoAnswer);
        }

        if (newest == null || !newest.Version.IsNewerThan(current))
        {
            _log.Read(_source.ReleasesApi, new Message("log.update.latest", current));
            return new UpdateCheckResult(UpdateCheckOutcome.UpToDate);
        }

        _log.Read(_source.ReleasesApi, new Message("log.update.found", newest.Version));
        return new UpdateCheckResult(UpdateCheckOutcome.NewVersion, newest);
    }
}
