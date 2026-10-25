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

        private void Write(HkmpSettingsFile file, bool fullSync, bool ping, bool pvp = false) =>
            file.Write(new HkmpOptions { FullSynchronisation = fullSync, DisplayPing = ping, IsPvpEnabled = pvp },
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
            Assert.False(file.Read().IsPvpEnabled);
        }

        [Fact]
        public void Missing_keys_read_as_hkmp_defaults()
        {
            var options = FileWith("{\"AuthKey\": \"x\"}").Read();

            Assert.False(options.FullSynchronisation);
            Assert.False(options.DisplayPing);
            Assert.False(options.IsPvpEnabled);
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

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Reads_pvp_from_the_server_settings(bool enabled)
        {
            var json = "{\"IsPvpEnabled\": " + (!enabled).ToString().ToLowerInvariant() +
                ", \"ServerSettings\": {\"IsPvpEnabled\": " + enabled.ToString().ToLowerInvariant() + "}}";

            Assert.Equal(enabled, FileWith(json).Read().IsPvpEnabled);
        }

        [Theory]
        [InlineData("{}")]
        [InlineData("{\"ServerSettings\": null}")]
        [InlineData("{\"ServerSettings\": {\"Port\": 7777}}")]
        public void Missing_pvp_defaults_to_off_and_can_be_enabled(string json)
        {
            var file = FileWith(json);
            Assert.False(file.Read().IsPvpEnabled);

            Write(file, fullSync: true, ping: false, pvp: true);

            Assert.True(file.Read().IsPvpEnabled);
            Assert.Equal(json, File.ReadAllText(file.Path + HkmpSettingsFile.BackupSuffix));
        }

        [Fact]
        public void Changing_pvp_preserves_other_keys_and_formatting_including_nested_names()
        {
            const string json = "{\n  \"AuthKey\": \"secret-key\", \"FullSynchronisation\": true, \"DisplayPing\": false," +
                "\n  \"Other\": {\"ServerSettings\": {\"IsPvpEnabled\": false}}," +
                "\n  \"ServerSettings\": {\"Other\": {\"IsPvpEnabled\": false}," +
                "\"Ports\": [7777, {\"Label\": \"braces } [ and \\\"quotes\\\"\"}]," +
                "\"IsPvpEnabled\" : false, \"IsBodyDamageEnabled\": true}," +
                "\n  \"IsPvpEnabled\": false\n}";
            var file = FileWith(json);

            Write(file, fullSync: true, ping: false, pvp: true);

            Assert.Equal(json.Replace("\"IsPvpEnabled\" : false", "\"IsPvpEnabled\" : true"), File.ReadAllText(file.Path));
            Assert.DoesNotContain("secret-key", _log.Text);
        }

        [Theory]
        [InlineData("{\"ServerSettings\": []}")]
        [InlineData("{\"ServerSettings\": true}")]
        [InlineData("{\"ServerSettings\": \"unknown\"}")]
        [InlineData("{\"ServerSettings\": {\"IsPvpEnabled\": true, \"IsPvpEnabled\": false}}")]
        public void Invalid_server_settings_are_not_overwritten(string json)
        {
            var file = FileWith(json);

            Assert.Throws<FormatException>(() => Write(file, fullSync: true, ping: false));

            Assert.Equal(json, File.ReadAllText(file.Path));
            Assert.False(File.Exists(file.Path + HkmpSettingsFile.BackupSuffix));
        }

        [Fact]
        public void Pvp_change_can_be_rolled_back()
        {
            const string json = "{\"ServerSettings\": {\"IsPvpEnabled\": false, \"Port\": 7777}}";
            var file = FileWith(json);
            var transaction = new Transaction(Path.Combine(_folder, "txn"), _log);
            file.Write(new HkmpOptions { FullSynchronisation = true, IsPvpEnabled = true }, transaction);

            transaction.Rollback();

            Assert.Equal(json, File.ReadAllText(file.Path));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Copy_keeps_pvp_and_changes_are_detected(bool enabled)
        {
            var options = new HkmpOptions { FullSynchronisation = true, DisplayPing = true, IsPvpEnabled = enabled };
            var copy = options.Copy();
            Assert.True(copy.SameAs(options));

            copy.IsPvpEnabled = !enabled;

            Assert.False(copy.SameAs(options));
            Assert.Equal(enabled, options.IsPvpEnabled);
        }
    }
}
