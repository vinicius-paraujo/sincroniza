using System;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Tests.Support;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Localization
{
    [Collection(LocalizerCollection.Name)]
    public class InstallLogLanguageTests : IDisposable
    {
        public void Dispose() => Localizer.Current = Language.English;

        [Fact]
        public void Lines_follow_the_language_chosen_after_they_were_recorded()
        {
            Localizer.Current = Language.PortugueseBrazil;
            var log = new InstallLog();
            log.Read(@"C:\game", new Message("log.game.executable"));
            var portuguese = log.Text;

            Localizer.Current = Language.English;

            Assert.Contains(Localizer.Get("log.kind.read"), log.Text);
            Assert.Contains(Localizer.Get("log.game.executable"), log.Text);
            Assert.NotEqual(portuguese, log.Text);
        }
    }
}
