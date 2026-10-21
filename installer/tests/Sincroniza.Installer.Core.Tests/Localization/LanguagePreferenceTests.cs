using System;
using System.IO;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Tests.Support;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Localization
{
    [Collection(LocalizerCollection.Name)]
    public class LanguagePreferenceTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "sincroniza-pref-" + Guid.NewGuid().ToString("N"));
        private readonly string _primary;
        private readonly string _fallback;

        public LanguagePreferenceTests()
        {
            _primary = Path.Combine(_root, "exe");
            _fallback = Path.Combine(_root, "appdata");
            Directory.CreateDirectory(_primary);
        }

        public void Dispose()
        {
            foreach (var file in Directory.GetFiles(_root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(_root, true);
        }

        private LanguagePreference Preference() => new LanguagePreference(_primary, _fallback, new InstallLog());

        [Fact]
        public void Nothing_is_saved_until_a_language_is_chosen()
        {
            Assert.Null(Preference().Load());
            Assert.False(File.Exists(Path.Combine(_primary, LanguagePreference.FileName)));
            Assert.False(Directory.Exists(_fallback));
        }

        [Fact]
        public void Saved_choice_is_loaded_next_time()
        {
            Preference().Save(Language.PortugueseBrazil);

            Assert.Same(Language.PortugueseBrazil, Preference().Load());
            Assert.True(File.Exists(Path.Combine(_primary, LanguagePreference.FileName)));
        }

        [Fact]
        public void Read_only_executable_folder_falls_back_to_app_data()
        {
            var blocked = Path.Combine(_primary, LanguagePreference.FileName);
            File.WriteAllText(blocked, "{}");
            File.SetAttributes(blocked, FileAttributes.ReadOnly);

            Preference().Save(Language.English);

            Assert.Same(Language.English, Preference().Load());
            Assert.True(File.Exists(Path.Combine(_fallback, LanguagePreference.FileName)));
        }

        [Fact]
        public void Unknown_or_corrupt_content_is_ignored()
        {
            File.WriteAllText(Path.Combine(_primary, LanguagePreference.FileName), "{\"language\":\"xx\"}");
            Assert.Null(Preference().Load());

            File.WriteAllText(Path.Combine(_primary, LanguagePreference.FileName), "not json");
            Assert.Null(Preference().Load());
        }
    }
}
