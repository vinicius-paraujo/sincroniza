using System.Linq;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Tests.Support;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Inspection
{
    public class ActionPlanTests
    {
        private static ActionKind[] KindsFor(FakeGame game, bool reinstall = false) =>
            TestServices.For(game).Diagnostician.Diagnose(game.Paths.Root, reinstall).Actions.Select(a => a.Kind).ToArray();

        [Fact]
        public void Vanilla_game_gets_the_full_installation_in_order()
        {
            using (var game = new FakeGame())
            {
                Assert.Equal(new[]
                {
                    ActionKind.DownloadApi, ActionKind.SaveOriginals, ActionKind.InstallApi,
                    ActionKind.InstallHkmp, ActionKind.InstallMod, ActionKind.EnableFullSync
                }, KindsFor(game));
            }
        }

        [Fact]
        public void Other_api_version_is_backed_up_instead_of_saved_as_original()
        {
            using (var game = new FakeGame().WithApiInstalled(version: 74).WithHkmp("2.4.3"))
            {
                var kinds = KindsFor(game);

                Assert.Contains(ActionKind.BackupApi, kinds);
                Assert.DoesNotContain(ActionKind.SaveOriginals, kinds);
                Assert.Contains(ActionKind.BackupHkmp, kinds);
            }
        }

        [Fact]
        public void Old_hkmp_only_touches_hkmp_and_the_option()
        {
            using (var game = new FakeGame().WithApiInstalled().WithHkmp("2.4.3"))
            {
                Assert.Equal(new[] { ActionKind.BackupHkmp, ActionKind.InstallHkmp, ActionKind.InstallMod, ActionKind.EnableFullSync }, KindsFor(game));
            }
        }

        [Fact]
        public void Up_to_date_with_full_sync_plans_nothing()
        {
            using (var game = new FakeGame().WithApiInstalled().WithEmbeddedHkmp().WithEmbeddedMod().WithSettings("{\"FullSynchronisation\": true}"))
            {
                Assert.Empty(KindsFor(game));
            }
        }

        [Fact]
        public void Up_to_date_without_full_sync_only_enables_it()
        {
            using (var game = new FakeGame().WithApiInstalled().WithEmbeddedHkmp().WithEmbeddedMod())
            {
                Assert.Equal(new[] { ActionKind.EnableFullSync }, KindsFor(game));
            }
        }

        [Fact]
        public void Reinstall_plans_everything_even_when_up_to_date()
        {
            using (var game = new FakeGame().WithApiInstalled().WithEmbeddedHkmp().WithSettings("{\"FullSynchronisation\": true}"))
            {
                var kinds = KindsFor(game, reinstall: true);

                Assert.Contains(ActionKind.DownloadApi, kinds);
                Assert.Contains(ActionKind.InstallHkmp, kinds);
                Assert.Contains(ActionKind.EnableFullSync, kinds);
            }
        }

        [Fact]
        public void Replanning_a_reinstall_reuses_facts_and_matches_a_fresh_diagnosis()
        {
            using (var game = new FakeGame().WithApiInstalled().WithEmbeddedHkmp().WithSettings("{\"FullSynchronisation\": true}"))
            {
                var diagnostician = TestServices.For(game).Diagnostician;
                var first = diagnostician.Diagnose(game.Paths.Root);

                var replanned = diagnostician.Replan(first, reinstall: true);

                Assert.Same(first.Facts, replanned.Facts);
                Assert.Equal(KindsFor(game, reinstall: true), replanned.Actions.Select(a => a.Kind));
            }
        }

        [Fact]
        public void Only_the_hkmp_backup_is_optional()
        {
            using (var game = new FakeGame().WithApiInstalled(version: 74).WithHkmp("2.4.3"))
            {
                var optional = TestServices.For(game).Diagnostician.Diagnose(game.Paths.Root).Actions.Where(a => a.IsOptional);

                Assert.Equal(new[] { ActionKind.BackupHkmp }, optional.Select(a => a.Kind));
            }
        }
    }
}
