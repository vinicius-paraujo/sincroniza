using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Logging;

namespace Sincroniza.Installer.Core.Steam;

public sealed class SteamLocator
{
    private const string HollowKnightAppId = "367520";

    private static readonly (string Key, string Value)[] RegistryRoots =
    {
        (@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"),
        (@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
        (@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath")
    };

    private readonly InstallLog _log;

    public SteamLocator(InstallLog log)
    {
        _log = log;
    }

    public string FindGame()
    {
        foreach (string library in Libraries())
        {
            var game = new GamePaths(Path.Combine(library, "steamapps", "common", "Hollow Knight"));
            if (game.HasExecutable)
            {
                _log.Read(game.Root, new Message("log.steam.game"));
                return game.Root;
            }
        }

        return null;
    }

    public string ReadBranch(GamePaths game)
    {
        string manifest = Path.Combine(game.SteamAppsFolder ?? string.Empty, $"appmanifest_{HollowKnightAppId}.acf");
        if (!File.Exists(manifest))
        {
            return null;
        }

        string branch = VdfReader.BetaKey(File.ReadAllText(manifest));
        _log.Read(manifest, new Message("log.steam.branch", (object)branch ?? new Message("log.steam.branch.default")));
        // An empty branch means the default one; null is reserved for "no manifest found".
        return branch ?? string.Empty;
    }

    private IEnumerable<string> Libraries()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach ((string key, string value) in RegistryRoots)
        {
            if (!(Registry.GetValue(key, value, null) is string root) || root.Length == 0)
            {
                continue;
            }

            _log.Read($@"{key}\{value}", new Message("log.steam.path"));
            string steam = Path.GetFullPath(root.Replace('/', '\\'));
            if (seen.Add(steam))
            {
                yield return steam;
            }

            string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(vdf))
            {
                continue;
            }

            _log.Read(vdf, new Message("log.steam.libraries"));
            foreach (string library in VdfReader.LibraryPaths(File.ReadAllText(vdf)))
            {
                if (seen.Add(library))
                {
                    yield return library;
                }
            }
        }
    }
}
