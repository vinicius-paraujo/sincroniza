using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Sincroniza.Installer.Core.Installation;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Platform;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Settings
{
    /// <summary>
    /// HKMP keeps its options next to the game's save data, outside the game folder. Apart from Sincroniza's
    /// own settings, this is the only file there the installer touches, and it never logs or exposes the
    /// AuthKey it contains.
    /// </summary>
    public sealed class HkmpSettingsFile
    {
        public const string FileName = "HkmpMod.GlobalSettings.json";
        public const string BackupSuffix = ".sincroniza-backup";

        private readonly InstallLog _log;

        public HkmpSettingsFile(string path, InstallLog log)
        {
            Path = path;
            _log = log;
        }

        public string Path { get; }

        public static string DefaultPath() =>
            System.IO.Path.Combine(KnownFolders.LocalLow(), "Team Cherry", "Hollow Knight", FileName);

        public HkmpOptions Read()
        {
            var options = new HkmpOptions();
            if (!File.Exists(Path))
            {
                return options;
            }

            IReadOnlyDictionary<string, object> values;
            try
            {
                values = JsonBooleanEditor.Parse(File.ReadAllText(Path));
            }
            catch (ArgumentException)
            {
                // HKMP itself falls back to defaults on a corrupt file, so inspection reports the same values.
                _log.Error(Path, new Message("log.settings.unreadable"));
                return options;
            }

            options.FullSynchronisation = values.TryGetValue(HkmpOptions.FullSynchronisationKey, out var sync) && sync is true;
            options.DisplayPing = values.TryGetValue(HkmpOptions.DisplayPingKey, out var ping) && ping is true;
            if (values.TryGetValue(HkmpOptions.ServerSettingsKey, out var server) &&
                server is Dictionary<string, object> settings)
            {
                options.IsPvpEnabled = settings.TryGetValue(HkmpOptions.IsPvpEnabledKey, out var pvp) && pvp is true;
            }

            _log.Read(Path, Describe(options));
            return options;
        }

        public void Write(HkmpOptions options, Transaction transaction)
        {
            var folder = System.IO.Path.GetDirectoryName(Path);
            WriteAccess.RejectReparsePoint(folder);
            Directory.CreateDirectory(folder);

            var original = File.Exists(Path) ? File.ReadAllText(Path) : "{}";
            var updated = HkmpOptions.Keys.Aggregate(original, (json, key) => JsonBooleanEditor.Set(json, key, options.Get(key)));
            updated = JsonBooleanEditor.SetNested(updated, HkmpOptions.ServerSettingsKey,
                HkmpOptions.IsPvpEnabledKey, options.IsPvpEnabled);
            JsonBooleanEditor.EnsureOnlyKeysChanged(original, updated,
                HkmpOptions.Keys.Concat(new[] { HkmpOptions.ServerSettingsKey }));

            transaction.Track(Path);
            if (File.Exists(Path))
            {
                File.Copy(Path, Path + BackupSuffix, true);
                _log.Write(Path + BackupSuffix, new Message("log.settings.backup"));
            }

            File.WriteAllText(Path, updated, new UTF8Encoding(false));
            _log.Write(Path, Describe(options));
        }

        private static string Describe(HkmpOptions options) =>
            $"{HkmpOptions.FullSynchronisationKey}={Lower(options.FullSynchronisation)}, " +
            $"{HkmpOptions.DisplayPingKey}={Lower(options.DisplayPing)}, " +
            $"{HkmpOptions.ServerSettingsKey}.{HkmpOptions.IsPvpEnabledKey}={Lower(options.IsPvpEnabled)}";

        private static string Lower(bool value) => value ? "true" : "false";
    }
}
