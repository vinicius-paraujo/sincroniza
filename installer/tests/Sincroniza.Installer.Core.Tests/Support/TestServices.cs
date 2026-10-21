namespace Sincroniza.Installer.Core.Tests.Support
{
    internal static class TestServices
    {
        public static InstallerServices For(FakeGame game, params string[] runningProcesses) =>
            InstallerServices.Create(game.Release, new FakeDownloader(game.ApiZip), new FakeProcessProbe(runningProcesses),
                game.SettingsPath);
    }
}
