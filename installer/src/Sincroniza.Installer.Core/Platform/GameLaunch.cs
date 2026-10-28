using System;
using System.IO;
using Sincroniza.Installer.Core.Steam;

namespace Sincroniza.Installer.Core.Platform
{
    /// <summary>
    /// How to start the game installed in a folder. Steam copies go through Steam, because launching the
    /// executable directly bypasses the overlay and makes Steam restart the game on its own.
    /// </summary>
    public sealed class GameLaunch
    {
        public const string SteamAppId = "367520";

        private GameLaunch(string target, string workingDirectory)
        {
            Target = target;
            WorkingDirectory = workingDirectory;
        }

        public string Target { get; }
        public string WorkingDirectory { get; }

        public static GameLaunch For(string gameFolder)
        {
            var paths = new GamePaths(gameFolder);
            var root = Path.GetFullPath(paths.Root);
            return IsSteamLibrary(root)
                ? new GameLaunch("steam://rungameid/" + SteamAppId, root)
                : new GameLaunch(paths.Executable, root);
        }

        private static bool IsSteamLibrary(string root) =>
            root.IndexOf(@"\steamapps\common\", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
