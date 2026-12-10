using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

namespace Sincroniza.Installer.Core.Updates;

/// <summary>
/// Reads GitHub's list of releases and keeps only those an update can use. Pre-releases count like final releases,
/// because every version of the beta is published as one.
/// </summary>
public static class ReleaseFeed
{
    private const string TagPrefix = "v";
    private const string DigestPrefix = "sha256:";

    /// <exception cref="FormatException">The text is not a list of releases.</exception>
    public static IReadOnlyList<AvailableRelease> Parse(string json, UpdateSource source)
    {
        object[] releases;
        try
        {
            // The default limit of 2 MB is about one page of releases with long notes.
            releases = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.DeserializeObject(json) as object[];
        }
        catch (ArgumentException ex)
        {
            throw new FormatException(ex.Message, ex);
        }

        if (releases == null)
        {
            throw new FormatException("The answer is not a list of releases.");
        }

        return releases.OfType<IDictionary<string, object>>()
            .Select(release => Read(release, source))
            .Where(release => release != null)
            .ToList();
    }

    public static AvailableRelease Newest(IEnumerable<AvailableRelease> releases) =>
        releases.Aggregate((AvailableRelease)null,
            (newest, release) => newest == null || release.Version.IsNewerThan(newest.Version) ? release : newest);

    private static AvailableRelease Read(IDictionary<string, object> release, UpdateSource source)
    {
        if (Value(release, "draft") is true)
        {
            return null;
        }

        string tag = Value(release, "tag_name") as string;
        string page = Value(release, "html_url") as string;
        if (tag == null || !tag.StartsWith(TagPrefix, StringComparison.Ordinal)
            || !ReleaseVersion.TryParse(tag.Substring(TagPrefix.Length), out ReleaseVersion version)
            || !source.IsReleasePage(page))
        {
            return null;
        }

        var assets = (Value(release, "assets") as IEnumerable ?? new object[0]).OfType<IDictionary<string, object>>().ToList();
        ReleaseAsset package = Asset(assets, AvailableRelease.PackageName, source);
        ReleaseAsset checksums = Asset(assets, AvailableRelease.ChecksumsName, source);
        return package == null || checksums == null ? null : new AvailableRelease(version, page, package, checksums);
    }

    // Both the address and the digest are required: without the digest, the download could not be checked against
    // a second source.
    private static ReleaseAsset Asset(IEnumerable<IDictionary<string, object>> assets, string name, UpdateSource source)
    {
        IDictionary<string, object> asset = assets.FirstOrDefault(a => Value(a, "name") as string == name);
        string url = asset == null ? null : Value(asset, "browser_download_url") as string;
        string digest = asset == null ? null : Value(asset, "digest") as string;
        if (!source.IsDownload(url) || digest == null || !digest.StartsWith(DigestPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        string sha256 = digest.Substring(DigestPrefix.Length).ToLowerInvariant();
        return ReleaseChecksums.IsSha256(sha256) ? new ReleaseAsset(url, sha256) : null;
    }

    private static object Value(IDictionary<string, object> map, string key) =>
        map.TryGetValue(key, out object value) ? value : null;
}
