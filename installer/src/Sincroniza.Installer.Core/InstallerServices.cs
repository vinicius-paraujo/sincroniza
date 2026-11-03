using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Inspection;
using Sincroniza.Installer.Core.Installation;
using Sincroniza.Installer.Core.Installation.Steps;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Platform;
using Sincroniza.Installer.Core.Settings;
using Sincroniza.Installer.Core.Steam;

namespace Sincroniza.Installer.Core
{
    /// <summary>
    /// The single place where the object graph is built, shared by the app and the tests so both run the same wiring.
    /// </summary>
    public sealed class InstallerServices
    {
        private InstallerServices(InstallLog log, IProcessProbe processes, SteamLocator steam, HkmpSettingsFile settings,
            ModSettingsFile modSettings, Diagnostician diagnostician, Installation.Installer installer)
        {
            ModSettings = modSettings;
            Log = log;
            Processes = processes;
            Steam = steam;
            Settings = settings;
            Diagnostician = diagnostician;
            Installer = installer;
        }

        public InstallLog Log { get; }
        public IProcessProbe Processes { get; }
        public SteamLocator Steam { get; }
        public HkmpSettingsFile Settings { get; }
        public ModSettingsFile ModSettings { get; }
        public Diagnostician Diagnostician { get; }
        public Installation.Installer Installer { get; }

        public static InstallerServices CreateDefault() =>
            Create(ApiRelease.Official, new HttpDownloader(), new ProcessProbe(), HkmpSettingsFile.DefaultPath());

        public static InstallerServices Create(ApiRelease release, IDownloader downloader, IProcessProbe processes,
            string settingsPath)
        {
            var log = new InstallLog();
            var package = new HkmpPackage();
            var mod = new ModPackage();
            var steam = new SteamLocator(log);
            var settings = new HkmpSettingsFile(settingsPath, log);

            var collector = new FactsCollector(processes, new ApiInspector(release, log), new HkmpInspector(package, log), new ModInspector(mod),
                settings, steam, log);
            var diagnostician = new Diagnostician(collector, new StateResolver(release), new ActionPlanner(release, mod.Version));

            var installer = new Installation.Installer(new IInstallStep[]
            {
                new DownloadApiStep(new ApiDownload(downloader, release, log)),
                new SaveOriginalsStep(),
                new BackupApiStep(release),
                new InstallApiStep(),
                new BackupHkmpStep(),
                new InstallHkmpStep(package),
                new InstallModStep(mod),
                new EnableFullSyncStep(settings)
            }, log);

            var modSettings = new ModSettingsFile(
                System.IO.Path.Combine(System.IO.Path.GetDirectoryName(settingsPath), ModSettingsFile.FileName), log);
            return new InstallerServices(log, processes, steam, settings, modSettings, diagnostician, installer);
        }
    }
}
