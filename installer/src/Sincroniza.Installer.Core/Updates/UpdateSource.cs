using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Sincroniza.Installer.Core.Updates;

/// <summary>
/// The only repository the installer asks for new versions, and the only addresses it accepts from that
/// repository's answer. The repository is fixed at build time, so a published build cannot be pointed elsewhere.
/// </summary>
public sealed class UpdateSource
{
    private const string RepositoryMetadataKey = "UpdateRepository";
    private static readonly Regex RepositoryPattern = new Regex(@"^[A-Za-z0-9-]+/[A-Za-z0-9._-]+$");

    public UpdateSource(string repository)
    {
        if (repository == null || !RepositoryPattern.IsMatch(repository))
        {
            throw new ArgumentException("A repository is written as owner/name.", nameof(repository));
        }

        Repository = repository;
    }

    public static UpdateSource Official { get; } = new UpdateSource(typeof(UpdateSource).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == RepositoryMetadataKey).Value);

    public string Repository { get; }

    public string ReleasesApi => $"https://api.github.com/repos/{Repository}/releases";

    public bool IsDownload(string url) => HasPrefix(url, $"https://github.com/{Repository}/releases/download/");

    public bool IsReleasePage(string url) => HasPrefix(url, $"https://github.com/{Repository}/releases/tag/");

    // Case matters: GitHub serves the same repository under any case, but an exact match leaves no room for doubt.
    private static bool HasPrefix(string url, string prefix) =>
        url != null && url.StartsWith(prefix, StringComparison.Ordinal) && url.Length > prefix.Length
        && !url.Contains("..");
}
