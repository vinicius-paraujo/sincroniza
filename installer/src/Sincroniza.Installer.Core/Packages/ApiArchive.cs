using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Reading;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Packages
{
    /// <summary>
    /// Extracts only the files the release declares, each with its expected hash. A strict allow-list
    /// rules out path traversal and any file that was added to a tampered archive.
    /// </summary>
    public static class ApiArchive
    {
        public static void ExtractVerified(string zipPath, ApiRelease release, string stagingFolder)
        {
            Directory.CreateDirectory(stagingFolder);
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in archive.Entries.Where(e => e.Length > 0 || !e.FullName.EndsWith("/")))
                {
                    if (!release.Files.TryGetValue(entry.FullName, out var expectedHash))
                    {
                        throw new InvalidOperationException(Localizer.Get("error.api.unexpected", entry.FullName));
                    }

                    var target = Path.Combine(stagingFolder, entry.FullName);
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
}
