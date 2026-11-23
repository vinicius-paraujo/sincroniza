using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Reading;
using Sincroniza.Installer.Core.Steam;

namespace Sincroniza.Installer.Core.Packages;

/// <summary>
/// The Skin Pack: community skins published apart from the mod, which the player downloads and picks here.
/// </summary>
/// <remarks>
/// The archive only holds images and their descriptions, so a modified pack cannot run code; the mod checks
/// every skin again before using it. A pack whose hash is not one of the official releases is still allowed
/// after a warning, because a group may agree on its own pack.
/// </remarks>
public sealed class SkinPack
{
    public const string FolderName = "Skins";

    // Hashes of the packs published in the releases. The pack build is deterministic, so each version has one.
    public static readonly IReadOnlyDictionary<string, string> Official = new Dictionary<string, string>
    {
        ["00d1f13c1b12e4ac622740933684d05295ca0db3c256b59a35274c7be21d2056"] = "1.1.0",
    };

    // A decoded 4096 sheet is 64 MB; no legitimate entry is larger, and the limit stops archive bombs.
    private const long MaxEntryBytes = 64L * 1024 * 1024;
    private const long MaxPackBytes = 2048L * 1024 * 1024;
    private static readonly Regex SkinFolder = new Regex("^[a-z0-9][a-z0-9-]{0,47}$");
    private static readonly string[] SkinFiles = { "skin.json", "Knight.png", "Sprint.png" };
    // A skin without a portrait shows the frame from its sheet instead.
    private static readonly string[] OptionalSkinFiles = { "Preview.png" };
    private static readonly string[] PackFiles = { "pack.json", "CREDITS.txt" };

    private SkinPack(string path, string sha256, IReadOnlyList<string> skins)
    {
        Path = path;
        Sha256 = sha256;
        Skins = skins;
    }

    public string Path { get; }
    public string Sha256 { get; }
    public IReadOnlyList<string> Skins { get; }
    public bool IsOfficial => Official.ContainsKey(Sha256);
    public string OfficialVersion => Official.TryGetValue(Sha256, out string version) ? version : null;

    /// <summary>Reads the archive without extracting anything.</summary>
    /// <param name="problem">Why the archive cannot be installed, or null when it can.</param>
    public static SkinPack Inspect(string path, out Message problem)
    {
        problem = null;
        try
        {
            string hash = Hashing.Sha256(path);
            using (ZipArchive archive = ZipFile.OpenRead(path))
            {
                var folders = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
                long total = 0;
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/');
                    if (name.EndsWith("/", StringComparison.Ordinal)) continue;
                    total += entry.Length;
                    if (entry.Length > MaxEntryBytes || total > MaxPackBytes)
                    {
                        problem = new Message("skins.pack.too.large");
                        return null;
                    }

                    string[] parts = name.Split('/');
                    if (parts.Length == 2 && parts[0] == FolderName && PackFiles.Contains(parts[1])) continue;
                    // Only these exact paths are accepted, so nothing can be written outside the Skins folder.
                    if (parts.Length != 3 || parts[0] != FolderName || !SkinFolder.IsMatch(parts[1]) || !SkinFiles.Concat(OptionalSkinFiles).Contains(parts[2]))
                    {
                        problem = new Message("skins.pack.unexpected", name);
                        return null;
                    }

                    if (!folders.TryGetValue(parts[1], out HashSet<string> files)) folders[parts[1]] = files = new HashSet<string>();
                    files.Add(parts[2]);
                }

                string incomplete = folders.Where(folder => !SkinFiles.All(folder.Value.Contains)).Select(folder => folder.Key).FirstOrDefault();
                if (incomplete != null)
                {
                    problem = new Message("skins.pack.incomplete", incomplete);
                    return null;
                }

                if (folders.Count == 0)
                {
                    problem = new Message("skins.pack.empty");
                    return null;
                }

                return new SkinPack(path, hash, folders.Keys.OrderBy(name => name, StringComparer.Ordinal).ToList());
            }
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
        {
            problem = new Message("skins.pack.unreadable", ex.Message);
            return null;
        }
    }

    /// <summary>
    /// Replaces the installed pack with this one. The whole folder is replaced, so a skin removed from the pack
    /// also leaves the game.
    /// </summary>
    public void Install(GamePaths game, InstallLog log)
    {
        string target = System.IO.Path.Combine(game.Sincroniza, FolderName);
        string incoming = target + ".incoming";
        string previous = target + ".previous";
        Delete(incoming);
        Delete(previous);
        try
        {
            Directory.CreateDirectory(incoming);
            using (ZipArchive archive = ZipFile.OpenRead(Path))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/');
                    if (name.EndsWith("/", StringComparison.Ordinal)) continue;
                    // Inspect accepted only Skins/<file> and Skins/<skin>/<file>, so the path stays inside.
                    string destination = System.IO.Path.Combine(incoming, name.Substring(FolderName.Length + 1).Replace('/', System.IO.Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(destination));
                    entry.ExtractToFile(destination);
                }
            }

            if (Directory.Exists(target)) Directory.Move(target, previous);
            Directory.Move(incoming, target);
            Delete(previous);
            log.Write(target, new Message("skins.pack.installed", Skins.Count, OfficialVersion ?? Hashing.Short(Sha256)));
        }
        catch
        {
            // The previous pack comes back whole, never a mix of two packs.
            if (!Directory.Exists(target) && Directory.Exists(previous)) Directory.Move(previous, target);
            Delete(incoming);
            throw;
        }
    }

    private static void Delete(string folder)
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }
}
