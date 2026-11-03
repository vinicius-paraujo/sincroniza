using System;
using System.IO;
using Sincroniza.Installer.Core.Installation;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Settings;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Settings
{
    public sealed class ModSettingsFileTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        private readonly InstallLog _log = new InstallLog();

        public ModSettingsFileTests() => Directory.CreateDirectory(_folder);

        public void Dispose() => Directory.Delete(_folder, true);

        private ModSettingsFile File(string json = null)
        {
            var path = Path.Combine(_folder, ModSettingsFile.FileName);
            if (json != null) System.IO.File.WriteAllText(path, json);
            return new ModSettingsFile(path, _log);
        }

        private void Write(ModSettingsFile file, bool enabled)
        {
            var transaction = new Transaction(Path.Combine(_folder, "transaction"), _log);
            file.WriteSkinsEnabled(enabled, transaction);
            transaction.Commit();
        }

        [Theory]
        [InlineData(null)]
        [InlineData("{}")]
        [InlineData("{\"Selected\": 2}")]
        [InlineData("not json")]
        public void Skins_default_to_on(string json) => Assert.True(File(json).ReadSkinsEnabled());

        [Fact]
        public void A_missing_file_is_created_with_the_choice()
        {
            var file = File();

            Write(file, false);

            Assert.False(file.ReadSkinsEnabled());
        }

        [Fact]
        public void Changing_skins_keeps_the_selected_visual()
        {
            var file = File("{\"Selected\": 2, \"SkinsEnabled\": true}");

            Write(file, false);

            Assert.Equal("{\"Selected\": 2, \"SkinsEnabled\": false}", System.IO.File.ReadAllText(file.Path));
        }
    }
}
