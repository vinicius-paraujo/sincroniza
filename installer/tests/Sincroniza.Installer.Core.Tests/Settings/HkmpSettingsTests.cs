using System;
using System.IO;
using Sincroniza.Installer.Core.Installation;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Settings;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Settings
{
    public class HkmpSettingsTests : IDisposable
    {
        private const string Original =
            "{\n  \"AuthKey\": \"secret-key\",\n  \"FullSynchronisation\": false,\n  \"Keybinds\": { \"Ping\": 1 }\n}";

        private readonly string _folder = Path.Combine(Path.GetTempPath(), "sincroniza-settings-" + Guid.NewGuid().ToString("N"));
        private readonly InstallLog _log = new InstallLog();

        public HkmpSettingsTests()
        {
            Directory.CreateDirectory(_folder);
        }

        public void Dispose() => Directory.Delete(_folder, true);

        private HkmpSettingsFile FileWith(string content)
        {
            var path = Path.Combine(_folder, HkmpSettingsFile.FileName);
            if (content != null)
            {
                File.WriteAllText(path, content);
            }

            return new HkmpSettingsFile(path, _log);
        }

        private void Write(HkmpSettingsFile file, bool fullSync, bool ping) =>
            file.Write(new HkmpOptions { FullSynchronisation = fullSync, DisplayPing = ping },
                new Transaction(Path.Combine(_folder, "txn"), _log));

        [Fact]
        public void Changes_only_managed_keys_and_keeps_everything_else_verbatim()
        {
            var file = FileWith(Original);

            Write(file, fullSync: true, ping: false);

            var updated = File.ReadAllText(file.Path);
            Assert.Contains("\"FullSynchronisation\": true", updated);
            Assert.Contains("\"AuthKey\": \"secret-key\"", updated);
            Assert.Contains("\"Keybinds\": { \"Ping\": 1 }", updated);
            Assert.True(file.Read().FullSynchronisation);
        }

        [Fact]
        public void Keeps_a_copy_of_the_original()
        {
            var file = FileWith(Original);

            Write(file, fullSync: true, ping: true);

            Assert.Equal(Original, File.ReadAllText(file.Path + HkmpSettingsFile.BackupSuffix));
        }

        [Fact]
        public void Creates_the_file_when_hkmp_never_ran()
        {
            var file = FileWith(null);

            Write(file, fullSync: true, ping: false);

            Assert.True(file.Read().FullSynchronisation);
            Assert.False(file.Read().DisplayPing);
        }

        [Fact]
        public void Missing_keys_read_as_hkmp_defaults()
        {
            var options = FileWith("{\"AuthKey\": \"x\"}").Read();

            Assert.False(options.FullSynchronisation);
            Assert.False(options.DisplayPing);
        }

        [Fact]
        public void Never_logs_the_auth_key()
        {
            var file = FileWith(Original);

            file.Read();
            Write(file, fullSync: true, ping: false);

            Assert.DoesNotContain("secret-key", _log.Text);
        }

        [Fact]
        public void Editor_refuses_to_change_unmanaged_keys()
        {
            Assert.Throws<InvalidOperationException>(() =>
                JsonBooleanEditor.EnsureOnlyKeysChanged("{\"A\": true}", "{\"A\": false}", new[] { "B" }));
        }
    }
}
