using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Reading;
using Sincroniza.Installer.Core.Settings;
using Sincroniza.Installer.Core.Tests.Support;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Installation
{
    [Collection(LocalizerCollection.Name)]
    public class InstallerTests
    {
        private static async Task<InstallerServices> InstallAsync(FakeGame game, bool includeOptional = true)
        {
            var services = TestServices.For(game);
            var diagnosis = services.Diagnostician.Diagnose(game.Paths.Root);
            await services.Installer.RunAsync(diagnosis, includeOptional, _ => { });
            return services;
        }

        [Fact]
        public async Task Vanilla_game_ends_up_to_date_with_full_sync()
        {
            using (var game = new FakeGame())
            {
                var services = await InstallAsync(game);

                var after = services.Diagnostician.Diagnose(game.Paths.Root);
                Assert.Equal(InstallState.E8UpToDate, after.State);
                Assert.True(after.Facts.FullSyncEnabled);
                Assert.True(after.IsInstalled);
                Assert.Equal(ModStatus.UpToDate, after.Facts.Mod);
                Assert.False(services.Settings.Read().IsPvpEnabled);
                Assert.Empty(after.Actions);
            }
        }

        [Fact]
        public async Task Originals_are_kept_with_scarab_naming()
        {
            using (var game = new FakeGame())
            {
                var originalAssembly = Hashing.Sha256(game.Paths.GameAssembly);

                await InstallAsync(game);

                Assert.Equal(originalAssembly, Hashing.Sha256(game.Paths.GameAssembly + ".v"));
                Assert.Equal("original mscorlib", File.ReadAllText(Path.Combine(game.Paths.Managed, "mscorlib.dll.v")));
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Reinstall_preserves_the_existing_pvp_choice(bool enabled)
        {
            var settings = "{\"FullSynchronisation\":true,\"ServerSettings\":{\"IsPvpEnabled\":" +
                enabled.ToString().ToLowerInvariant() + ",\"IsBodyDamageEnabled\":true}}";
            using (var game = new FakeGame().WithApiInstalled().WithEmbeddedHkmp().WithSettings(settings))
            {
                var services = TestServices.For(game);
                var diagnosis = services.Diagnostician.Diagnose(game.Paths.Root, reinstall: true);

                await services.Installer.RunAsync(diagnosis, true, _ => { });

                Assert.Equal(enabled, services.Settings.Read().IsPvpEnabled);
                Assert.Contains("\"IsBodyDamageEnabled\":true", File.ReadAllText(game.SettingsPath));
                Assert.Equal(settings, File.ReadAllText(game.SettingsPath + HkmpSettingsFile.BackupSuffix));
            }
        }

        [Fact]
        public async Task Existing_original_backup_is_never_overwritten()
        {
            using (var game = new FakeGame().WithModsFolderOnly())
            {
                var scarabCopy = game.Paths.GameAssembly + ".v";
                File.WriteAllText(scarabCopy, "copy made by scarab");

                await InstallAsync(game);

                Assert.Equal("copy made by scarab", File.ReadAllText(scarabCopy));
            }
        }

        [Fact]
        public async Task Upgrading_hkmp_keeps_user_files_and_makes_a_backup()
        {
            using (var game = new FakeGame().WithApiInstalled().WithHkmp("2.4.3"))
            {
                await InstallAsync(game);

                Assert.Equal("{\"user\":\"kept\"}", File.ReadAllText(Path.Combine(game.Paths.Hkmp, "whitelist.json")));
                var backup = Directory.GetDirectories(game.Paths.Root, "HKMP-backup-2.4.3-*").Single();
                Assert.True(File.Exists(Path.Combine(backup, "HKMP.dll")));
            }
        }

        [Fact]
        public async Task Unchecked_backup_is_skipped()
        {
            using (var game = new FakeGame().WithApiInstalled().WithHkmp("2.4.3"))
            {
                await InstallAsync(game, includeOptional: false);

                Assert.Empty(Directory.GetDirectories(game.Paths.Root, "HKMP-backup-*"));
            }
        }

        [Fact]
        public async Task Everything_done_is_written_to_the_log_file()
        {
            using (var game = new FakeGame())
            {
                var services = await InstallAsync(game);

                var log = File.ReadAllText(Path.Combine(game.Paths.Root, "Sincroniza.log"));
                Assert.Contains(Localizer.Get("log.kind.download"), log);
                Assert.Contains(Localizer.Get("log.kind.write"), log);
                Assert.Equal(services.Log.FilePath, Path.Combine(game.Paths.Root, "Sincroniza.log"));
            }
        }

        [Fact]
        public async Task Tampered_download_is_rejected_and_nothing_changes()
        {
            using (var game = new FakeGame())
            {
                File.AppendAllText(game.ApiZip, "tampered");
                var before = Hashing.Sha256(game.Paths.GameAssembly);
                var services = TestServices.For(game);
                var diagnosis = services.Diagnostician.Diagnose(game.Paths.Root);

                await Assert.ThrowsAsync<InvalidOperationException>(() => services.Installer.RunAsync(diagnosis, true, _ => { }));

                Assert.Equal(before, Hashing.Sha256(game.Paths.GameAssembly));
                Assert.False(Directory.Exists(game.Paths.Hkmp));
                Assert.False(File.Exists(game.SettingsPath));
            }
        }

        [Fact]
        public async Task Failure_after_files_were_replaced_rolls_them_back()
        {
            using (var game = new FakeGame().WithApiInstalled().WithHkmp("2.4.3").WithSettings("not json"))
            {
                var hkmpBefore = Hashing.Sha256(game.Paths.HkmpAssembly);
                var services = TestServices.For(game);
                var diagnosis = services.Diagnostician.Diagnose(game.Paths.Root);

                await Assert.ThrowsAnyAsync<Exception>(() => services.Installer.RunAsync(diagnosis, true, _ => { }));

                Assert.Equal(hkmpBefore, Hashing.Sha256(game.Paths.HkmpAssembly));
                Assert.False(File.Exists(Path.Combine(game.Paths.Hkmp, "BouncyCastle.Cryptography.dll")));
                Assert.False(File.Exists(Path.Combine(game.Paths.Sincroniza, "Sincroniza.Client.dll")));
            }
        }

        [Fact]
        public async Task Progress_reports_each_action_in_order()
        {
            using (var game = new FakeGame())
            {
                var services = TestServices.For(game);
                var diagnosis = services.Diagnostician.Diagnose(game.Paths.Root);
                var started = new System.Collections.Generic.List<int>();

                await services.Installer.RunAsync(diagnosis, true, started.Add);

                Assert.Equal(Enumerable.Range(0, diagnosis.Actions.Count), started);
            }
        }
    }
}
