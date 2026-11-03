using System;
using System.IO;
using System.Text;
using Sincroniza.Installer.Core.Installation;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Platform;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Settings
{
    /// <summary>
    /// Sincroniza's own options, which the Modding API keeps beside HKMP's settings file.
    /// </summary>
    public sealed class ModSettingsFile
    {
        public const string FileName = "SincronizaMod.GlobalSettings.json";
        public const string SkinsEnabledKey = "SkinsEnabled";

        private readonly InstallLog _log;

        public ModSettingsFile(string path, InstallLog log)
        {
            Path = path;
            _log = log;
        }

        public string Path { get; }

        public bool ReadSkinsEnabled()
        {
            if (!File.Exists(Path))
            {
                return true;
            }

            try
            {
                var enabled = !JsonBooleanEditor.Parse(File.ReadAllText(Path)).TryGetValue(SkinsEnabledKey, out var value)
                    || !(value is false);
                _log.Read(Path, Describe(enabled));
                return enabled;
            }
            catch (ArgumentException)
            {
                // The mod falls back to its defaults on a corrupt file, so inspection reports the same value.
                _log.Error(Path, new Message("log.settings.unreadable"));
                return true;
            }
        }

        public void WriteSkinsEnabled(bool enabled, Transaction transaction)
        {
            var folder = System.IO.Path.GetDirectoryName(Path);
            WriteAccess.RejectReparsePoint(folder);
            Directory.CreateDirectory(folder);

            var original = File.Exists(Path) ? File.ReadAllText(Path) : "{}";
            var updated = JsonBooleanEditor.Set(original, SkinsEnabledKey, enabled);
            JsonBooleanEditor.EnsureOnlyKeysChanged(original, updated, new[] { SkinsEnabledKey });

            transaction.Track(Path);
            if (File.Exists(Path))
            {
                File.Copy(Path, Path + HkmpSettingsFile.BackupSuffix, true);
                _log.Write(Path + HkmpSettingsFile.BackupSuffix, new Message("log.settings.backup"));
            }

            File.WriteAllText(Path, updated, new UTF8Encoding(false));
            _log.Write(Path, Describe(enabled));
        }

        private static string Describe(bool enabled) => $"{SkinsEnabledKey}={(enabled ? "true" : "false")}";
    }
}
