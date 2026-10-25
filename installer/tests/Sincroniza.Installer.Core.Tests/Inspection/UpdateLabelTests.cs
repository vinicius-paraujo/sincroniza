using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Sincroniza.Installer.App.ViewModels;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Tests.Support;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Inspection
{
    [Collection(LocalizerCollection.Name)]
    public sealed class UpdateLabelTests : IDisposable
    {
        public void Dispose() => Localizer.Current = Language.English;

        [Theory]
        [InlineData("en", "Install", "Update")]
        [InlineData("pt-BR", "Instalar", "Atualizar")]
        public void An_existing_mod_offers_update_and_a_missing_mod_offers_install(string language, string install, string update)
        {
            Localizer.Current = Language.Supported.Single(item => item.Id == language);
            using (var game = new FakeGame().WithApiInstalled().WithEmbeddedHkmp().WithSettings("{\"FullSynchronisation\":true}"))
            {
                var services = TestServices.For(game);
                var missing = services.Diagnostician.Diagnose(game.Paths.Root);
                Assert.Equal(install, PrimaryButton.For(missing, InstallPhase.Setup, 0, true).Label);

                game.WithEmbeddedMod();
                File.WriteAllText(Path.Combine(game.Paths.Sincroniza, "Sincroniza.Server.dll"), "previous build");
                var existing = services.Diagnostician.Diagnose(game.Paths.Root);
                var button = PrimaryButton.For(existing, InstallPhase.Setup, 0, true);
                Assert.Equal(update, button.Label);
                Assert.Equal(PrimaryIntent.Install, button.Intent);
                Assert.True(button.IsEnabled);
                Assert.Contains(update, existing.Actions.Single(action => action.Kind == ActionKind.InstallMod).Label.ToString());
            }
        }

        [Fact]
        public void An_older_mod_version_is_detected_without_loading_its_code()
        {
            using (var game = new FakeGame().WithApiInstalled().WithEmbeddedHkmp().WithEmbeddedMod())
            {
                var path = Path.Combine(game.Paths.Sincroniza, "Sincroniza.Core.dll");
                using (var module = ModuleDefinition.ReadModule(path, new ReaderParameters { InMemory = true }))
                {
                    var type = module.GetType("Sincroniza.Core.Versioning.ModVersion");
                    type.Fields.Single(field => field.Name == "Major").Constant = 0;
                    type.Fields.Single(field => field.Name == "Minor").Constant = 1;
                    type.Fields.Single(field => field.Name == "Patch").Constant = 0;
                    module.Write(path);
                }
                var diagnosis = TestServices.For(game).Diagnostician.Diagnose(game.Paths.Root);
                Assert.Equal(ModStatus.OtherBuild, diagnosis.Facts.Mod);
                Assert.Equal("0.1.0", diagnosis.Facts.ModVersion);
                Assert.False(diagnosis.IsInstalled);
                Assert.Contains(diagnosis.Actions, action => action.Kind == ActionKind.InstallMod);
            }
        }

        [Fact]
        public void The_installer_payload_reports_the_requested_release()
        {
            Assert.Equal("1.0.2", new ModPackage().Version);
        }
    }
}
