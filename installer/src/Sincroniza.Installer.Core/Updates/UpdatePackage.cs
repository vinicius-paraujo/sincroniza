using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Platform;
using Sincroniza.Installer.Core.Reading;

namespace Sincroniza.Installer.Core.Updates;

/// <summary>
/// Downloads a release and leaves its installer files in a work folder, each one checked. Nothing outside the work
/// folder changes here, so any failure leaves the installed files as they were.
/// </summary>
public sealed class UpdatePackage
{
    /// <summary>The folder inside the zip that holds the installer, as pack.ps1 builds it.</summary>
    private const string PackageRoot = "Sincroniza/";
    public const string ExecutableName = "Sincroniza.exe";

    // The small checksum file comes first; the rest of the bar is the zip.
    private const double ChecksumsShare = 0.05;

    private readonly IDownloader _downloader;
    private readonly UpdateSource _source;
    private readonly InstallLog _log;

    public UpdatePackage(IDownloader downloader, UpdateSource source, InstallLog log)
    {
        _downloader = downloader;
        _source = source;
        _log = log;
    }

    /// <returns>The folder with the verified installer files, laid out as in the installer's own folder.</returns>
    /// <exception cref="InvalidDataException">A file is missing, unexpected or differs from its published hash.</exception>
    public async Task<string> PrepareAsync(AvailableRelease release, string workFolder, IProgress<double> progress)
    {
        string checksumsPath = await DownloadAsync(release.Checksums, AvailableRelease.ChecksumsName, workFolder,
            new Progress<double>(p => progress?.Report(p * ChecksumsShare))).ConfigureAwait(false);
        IReadOnlyDictionary<string, string> checksums = ReadChecksums(checksumsPath);

        string packagePath = await DownloadAsync(release.Package, AvailableRelease.PackageName, workFolder,
            new Progress<double>(p => progress?.Report(ChecksumsShare + p * (1 - ChecksumsShare)))).ConfigureAwait(false);
        if (!checksums.TryGetValue(AvailableRelease.PackageName, out string listed) || listed != release.Package.Sha256)
        {
            throw Failure("error.update.hash", AvailableRelease.PackageName);
        }

        string staging = Path.Combine(workFolder, "installer");
        Extract(packagePath, checksums, staging);
        return staging;
    }

    private async Task<string> DownloadAsync(ReleaseAsset asset, string name, string workFolder, IProgress<double> progress)
    {
        if (!_source.IsDownload(asset.Url))
        {
            throw Failure("error.update.address", asset.Url);
        }

        string path = Path.Combine(workFolder, name);
        try
        {
            await _downloader.DownloadAsync(asset.Url, path, progress).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
        {
            // One kind of failure for the screen: whatever went wrong, nothing outside the work folder changed.
            throw Failure("error.update.download", ex.Message);
        }

        _log.Download(asset.Url, new Message("log.update.downloaded", name));
        if (Hashing.Sha256(path) != asset.Sha256)
        {
            throw Failure("error.update.hash", name);
        }

        return path;
    }

    private static IReadOnlyDictionary<string, string> ReadChecksums(string path)
    {
        try
        {
            return ReleaseChecksums.Parse(File.ReadAllText(path));
        }
        catch (FormatException ex)
        {
            throw Failure("error.update.checksums", ex.Message);
        }
    }

    /// <summary>
    /// Only the files listed under the package root are accepted, each at its listed hash; an extra, a missing file
    /// or a path that would leave the staging folder stops the update.
    /// </summary>
    private void Extract(string packagePath, IReadOnlyDictionary<string, string> checksums, string staging)
    {
        var expected = checksums
            .Where(c => c.Key.StartsWith(PackageRoot, StringComparison.Ordinal))
            .ToDictionary(c => c.Key.Substring(PackageRoot.Length), c => c.Value, StringComparer.Ordinal);
        if (!expected.ContainsKey(ExecutableName))
        {
            throw Failure("error.update.missing", ExecutableName);
        }

        string root = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(root);
        var extracted = new HashSet<string>(StringComparer.Ordinal);
        using (ZipArchive archive = ZipFile.OpenRead(packagePath))
        {
            foreach (ZipArchiveEntry entry in archive.Entries.Where(e => !e.FullName.EndsWith("/", StringComparison.Ordinal)))
            {
                string name = entry.FullName.Replace('\\', '/');
                string relative = name.StartsWith(PackageRoot, StringComparison.Ordinal) ? name.Substring(PackageRoot.Length) : null;
                if (relative == null || !expected.TryGetValue(relative, out string hash))
                {
                    throw Failure("error.update.unexpected", name);
                }

                string target = Path.GetFullPath(Path.Combine(root, relative));
                if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                {
                    throw Failure("error.update.unexpected", name);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target));
                entry.ExtractToFile(target, true);
                if (Hashing.Sha256(target) != hash)
                {
                    throw Failure("error.update.hash", name);
                }

                extracted.Add(relative);
            }
        }

        var missing = expected.Keys.Where(name => !extracted.Contains(name)).ToList();
        if (missing.Count > 0)
        {
            throw Failure("error.update.missing", string.Join(", ", missing));
        }

        _log.Read(packagePath, new Message("log.update.verified", extracted.Count));
    }

    private static InvalidDataException Failure(string key, object detail) =>
        new InvalidDataException(Localizer.Get(key, detail));
}
