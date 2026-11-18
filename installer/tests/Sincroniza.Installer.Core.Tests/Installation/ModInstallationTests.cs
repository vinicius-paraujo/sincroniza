using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Tests.Support;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Installation;

public sealed class ModInstallationTests
{
    [Fact]
    public async Task Hkmp_alone_needs_the_mod_before_management_is_available()
    {
        using (FakeGame game = new FakeGame().WithApiInstalled().WithEmbeddedHkmp().WithSettings("{\"FullSynchronisation\":true}"))
        {
            InstallerServices services = TestServices.For(game);
            Diagnosis before = services.Diagnostician.Diagnose(game.Paths.Root);
            Assert.False(before.IsInstalled);
            Assert.Equal(new[] { ActionKind.InstallMod }, before.Actions.Select(a => a.Kind));

            await services.Installer.RunAsync(before, true, _ => { });

            Diagnosis after = services.Diagnostician.Diagnose(game.Paths.Root);
            Assert.True(after.IsInstalled);
            Assert.Empty(after.Actions);
            Assert.Equal(new ModPackage().Version, after.Facts.ModVersion);
        }
    }

    [Fact]
    public async Task Replaces_only_mod_binaries_and_keeps_player_files()
    {
        using (FakeGame game = new FakeGame().WithApiInstalled().WithEmbeddedHkmp().WithEmbeddedMod())
        {
            string changed = Path.Combine(game.Paths.Sincroniza, "Sincroniza.Server.dll");
            File.WriteAllText(changed, "older mod build");
            string settings = Path.Combine(game.Paths.Sincroniza, "player-settings.json");
            File.WriteAllText(settings, "player data");
            string otherMod = Path.Combine(game.Paths.Mods, "OtherMod.dll");
            File.WriteAllText(otherMod, "another mod");
            InstallerServices services = TestServices.For(game);
            Diagnosis before = services.Diagnostician.Diagnose(game.Paths.Root);
            Assert.Equal(ModStatus.OtherBuild, before.Facts.Mod);

            await services.Installer.RunAsync(before, true, _ => { });

            Assert.True(new ModPackage().IsInstalledIn(game.Paths.Sincroniza));
            Assert.Equal("player data", File.ReadAllText(settings));
            Assert.Equal("another mod", File.ReadAllText(otherMod));
            Assert.False(File.Exists(Path.Combine(game.Paths.Sincroniza, "Assembly-CSharp.dll")));
        }
    }

    [Fact]
    public async Task Failure_after_mod_update_restores_the_previous_binaries()
    {
        using (FakeGame game = new FakeGame().WithApiInstalled().WithEmbeddedHkmp().WithEmbeddedMod().WithSettings("not json"))
        {
            string changed = Path.Combine(game.Paths.Sincroniza, "Sincroniza.Server.dll");
            File.WriteAllText(changed, "previous mod");
            InstallerServices services = TestServices.For(game);
            Diagnosis before = services.Diagnostician.Diagnose(game.Paths.Root);

            await Assert.ThrowsAnyAsync<System.Exception>(() => services.Installer.RunAsync(before, true, _ => { }));

            Assert.Equal("previous mod", File.ReadAllText(changed));
            Assert.Equal("not json", File.ReadAllText(game.SettingsPath));
        }
    }

    [Fact]
    public void A_missing_mod_library_requires_repair()
    {
        using (FakeGame game = new FakeGame().WithApiInstalled().WithEmbeddedHkmp().WithEmbeddedMod())
        {
            File.Delete(Path.Combine(game.Paths.Sincroniza, "Sincroniza.Protocol.dll"));

            Diagnosis diagnosis = TestServices.For(game).Diagnostician.Diagnose(game.Paths.Root);

            Assert.False(diagnosis.IsInstalled);
            Assert.Equal(ModStatus.OtherBuild, diagnosis.Facts.Mod);
            Assert.Contains(diagnosis.Actions, action => action.Kind == ActionKind.InstallMod);
        }
    }

    [Fact]
    public void A_corrupt_core_library_is_reported_as_a_repair_without_reading_its_metadata()
    {
        using (FakeGame game = new FakeGame().WithApiInstalled().WithEmbeddedHkmp().WithEmbeddedMod())
        {
            File.WriteAllText(Path.Combine(game.Paths.Sincroniza, "Sincroniza.Core.dll"), "broken");

            Diagnosis diagnosis = TestServices.For(game).Diagnostician.Diagnose(game.Paths.Root);

            Assert.False(diagnosis.IsInstalled);
            Assert.Equal(ModStatus.OtherBuild, diagnosis.Facts.Mod);
            Assert.Contains(diagnosis.Actions, action => action.Kind == ActionKind.InstallMod);
        }
    }
}
