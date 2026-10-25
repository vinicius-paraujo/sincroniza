using System;
using System.IO;
using System.Linq;

namespace Sincroniza.Installer.Core.Steam
{
    /// <summary>
    /// Folder layout of a Hollow Knight installation with the Modding API.
    /// </summary>
    public sealed class GamePaths
    {
        // Steam ships "hollow_knight.exe" with "hollow_knight_Data" and GOG ships "Hollow Knight.exe" with
        // "Hollow Knight_Data"; the game code inside is identical. Each name is resolved on its own because
        // players sometimes rename the executable.
        private static readonly string[] ExecutableNames = { "hollow_knight.exe", "Hollow Knight.exe" };
        private static readonly string[] DataFolderNames = { "hollow_knight_Data", "Hollow Knight_Data" };

        public GamePaths(string root)
        {
            Root = (root ?? string.Empty).Trim();
        }

        public string Root { get; }
        public string Executable => Path.Combine(Root, FirstExisting(ExecutableNames, File.Exists));
        public string Managed => Path.Combine(Root, DataFolder, "Managed");
        public string GameAssembly => Path.Combine(Managed, "Assembly-CSharp.dll");
        public string Mods => Path.Combine(Managed, "Mods");
        public string Hkmp => Path.Combine(Mods, "HKMP");
        public string HkmpAssembly => Path.Combine(Hkmp, "HKMP.dll");
        public string Sincroniza => Path.Combine(Mods, "Sincroniza");

        public bool HasExecutable => Root.Length > 0 && File.Exists(Executable);

        /// <summary>
        /// Microsoft Store and Xbox installs live under WindowsApps, where Windows forbids changing files
        /// even for administrators, so installing there can only fail.
        /// </summary>
        public bool IsProtectedByWindows =>
            Path.GetFullPath(Root).IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0;

        private string DataFolder => FirstExisting(DataFolderNames, Directory.Exists);

        private string FirstExisting(string[] names, Func<string, bool> exists) =>
            Root.Length == 0 ? names[0] : names.FirstOrDefault(name => exists(Path.Combine(Root, name))) ?? names[0];

        public string SteamAppsFolder => Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(Root).TrimEnd('\\')));
    }
}
