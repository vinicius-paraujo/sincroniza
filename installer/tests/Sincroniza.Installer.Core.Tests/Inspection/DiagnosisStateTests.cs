using System.IO;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Tests.Support;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Inspection
{
    public class DiagnosisStateTests
    {
        private static InstallState StateOf(FakeGame game, params string[] running) =>
            TestServices.For(game, running).Diagnostician.Diagnose(game.Paths.Root).State;

        [Fact]
        public void Empty_path_is_not_found()
        {
            using (var game = new FakeGame())
            {
                Assert.Equal(InstallState.E0NotFound, TestServices.For(game).Diagnostician.Diagnose("").State);
            }
        }

        [Fact]
        public void Folder_without_executable_is_not_found()
        {
            using (var game = new FakeGame())
            {
                Assert.Equal(InstallState.E0NotFound, TestServices.For(game).Diagnostician.Diagnose(game.Paths.Managed).State);
            }
        }

        [Fact]
        public void Folder_protected_by_windows_is_unsupported()
        {
            using (var game = new FakeGame(@"WindowsApps\TeamCherry.HollowKnight\Content"))
            {
                Assert.Equal(InstallState.E1Unsupported, StateOf(game));
            }
        }

        [Fact]
        public void Folder_outside_a_steam_library_is_supported()
        {
            using (var game = new FakeGame(@"Games\Hollow Knight"))
            {
                Assert.Equal(InstallState.E3Vanilla, StateOf(game));
            }
        }

        [Fact]
        public void Gog_data_folder_layout_is_supported()
        {
            using (var game = new FakeGame(@"GOG Games\Hollow Knight", "Hollow Knight_Data", "Hollow Knight.exe"))
            {
                Assert.EndsWith(@"Hollow Knight_Data\Managed", game.Paths.Managed);
                Assert.EndsWith("Hollow Knight.exe", game.Paths.Executable);
                Assert.Equal(InstallState.E3Vanilla, StateOf(game));
            }
        }

        [Fact]
        public void Wrong_game_version_outside_steam_gives_a_store_neutral_instruction()
        {
            using (var game = new FakeGame(@"Games\Hollow Knight").WithGameVersion("1.5.12459"))
            {
                var steps = TestServices.For(game).Diagnostician.Diagnose(game.Paths.Root).BlockSteps;

                Assert.Contains(steps, step => step.Key == "state.e2.step.other");
                Assert.DoesNotContain(steps, step => step.Key == "state.e2.step.betas");
            }
        }

        [Fact]
        public void Wrong_game_version_blocks_with_instructions()
        {
            using (var game = new FakeGame().WithGameVersion("1.5.12459"))
            {
                var diagnosis = TestServices.For(game).Diagnostician.Diagnose(game.Paths.Root);

                Assert.Equal(InstallState.E2WrongGameVersion, diagnosis.State);
                Assert.True(diagnosis.IsBlocked);
                Assert.Empty(diagnosis.Actions);
            }
        }

        [Fact]
        public void Unmodded_game_is_vanilla()
        {
            using (var game = new FakeGame())
            {
                Assert.Equal(InstallState.E3Vanilla, StateOf(game));
            }
        }

        [Fact]
        public void Other_api_version_needs_reinstall()
        {
            using (var game = new FakeGame().WithApiInstalled(version: 74))
            {
                Assert.Equal(InstallState.E4ApiOtherVersion, StateOf(game));
            }
        }

        [Fact]
        public void Altered_api_files_need_reinstall()
        {
            using (var game = new FakeGame().WithApiInstalled())
            {
                File.WriteAllText(Path.Combine(game.Paths.Managed, "MMHOOK_Assembly-CSharp.dll"), "tampered");

                Assert.Equal(InstallState.E4ApiOtherVersion, StateOf(game));
            }
        }

        [Fact]
        public void Mods_folder_without_api_means_steam_restored_the_originals()
        {
            using (var game = new FakeGame().WithModsFolderOnly())
            {
                Assert.Equal(InstallState.E5ApiRestoredBySteam, StateOf(game));
            }
        }

        [Fact]
        public void Api_without_hkmp()
        {
            using (var game = new FakeGame().WithApiInstalled())
            {
                Assert.Equal(InstallState.E6NoHkmp, StateOf(game));
            }
        }

        [Fact]
        public void Hkmp_2x_is_old()
        {
            using (var game = new FakeGame().WithApiInstalled().WithHkmp("2.4.3"))
            {
                Assert.Equal(InstallState.E7OldHkmp, StateOf(game));
            }
        }

        [Fact]
        public void Embedded_hkmp_is_up_to_date()
        {
            using (var game = new FakeGame().WithApiInstalled().WithEmbeddedHkmp())
            {
                Assert.Equal(InstallState.E8UpToDate, StateOf(game));
            }
        }

        [Fact]
        public void Hkmp_3_with_other_binaries_is_unknown_and_needs_confirmation()
        {
            using (var game = new FakeGame().WithApiInstalled().WithHkmp("3.0.0"))
            {
                var diagnosis = TestServices.For(game).Diagnostician.Diagnose(game.Paths.Root);

                Assert.Equal(InstallState.E9UnknownHkmp, diagnosis.State);
                Assert.True(diagnosis.RequiresConfirmation);
            }
        }

        [Theory]
        [InlineData("hollow_knight")]
        [InlineData("Hollow Knight")]
        [InlineData("Scarab")]
        [InlineData("Lumafly")]
        public void Running_game_or_mod_manager_blocks(string process)
        {
            using (var game = new FakeGame())
            {
                Assert.Equal(InstallState.E10ProcessOpen, StateOf(game, process));
            }
        }

        [Fact]
        public void Read_only_game_assembly_means_no_permission()
        {
            using (var game = new FakeGame())
            {
                File.SetAttributes(game.Paths.GameAssembly, FileAttributes.ReadOnly);

                Assert.Equal(InstallState.E11NoPermission, StateOf(game));
            }
        }
    }
}
