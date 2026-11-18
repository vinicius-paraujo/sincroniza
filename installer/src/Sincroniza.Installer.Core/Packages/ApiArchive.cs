using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Reading;

namespace Sincroniza.Installer.Core.Packages;

/// <summary>
/// Extracts only the files the release declares, each with its expected hash. A strict allow-list
/// rules out path traversal and any file that was added to a tampered archive.
/// </summary>
public static class ApiArchive
{
    public static void ExtractVerified(string zipPath, ApiRelease release, string stagingFolder)
    {
        Directory.CreateDirectory(stagingFolder);
        using (ZipArchive archive = ZipFile.OpenRead(zipPath))
        {
            foreach (ZipArchiveEntry entry in archive.Entries.Where(e => e.Length > 0 || !e.FullName.EndsWith("/")))
            {
                if (!release.Files.TryGetValue(entry.FullName, out string expectedHash))
                {
                    throw new InvalidOperationException(Localizer.Get("error.api.unexpected", entry.FullName));
                }

                string target = Path.Combine(stagingFolder, entry.FullName);
                entry.ExtractToFile(target, true);
                if (Hashing.Sha256(target) != expectedHash)
                {
                    throw new InvalidOperationException(Localizer.Get("error.api.hash", entry.FullName));
                }
            }
        }

        var missing = release.Files.Keys.Where(name => !File.Exists(Path.Combine(stagingFolder, name))).ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException(Localizer.Get("error.api.incomplete", string.Join(", ", missing)));
        }
    }
}
