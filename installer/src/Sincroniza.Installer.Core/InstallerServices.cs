using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Inspection;
using Sincroniza.Installer.Core.Installation;
using Sincroniza.Installer.Core.Installation.Steps;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Platform;
using Sincroniza.Installer.Core.Settings;
using Sincroniza.Installer.Core.Steam;
using Sincroniza.Installer.Core.Updates;

namespace Sincroniza.Installer.Core;

/// <summary>
/// The single place where the object graph is built, shared by the app and the tests so both run the same wiring.
/// </summary>
public sealed class InstallerServices
{
    private InstallerServices(InstallLog log, IProcessProbe processes, SteamLocator steam, HkmpSettingsFile settings,
        ModSettingsFile modSettings, Diagnostician diagnostician, Installation.Installer installer, SelfUpdateServices selfUpdate)
    {
        ModSettings = modSettings;
        Log = log;
        Processes = processes;
        Steam = steam;
        Settings = settings;
        Diagnostician = diagnostician;
        Installer = installer;
        SelfUpdate = selfUpdate;
    }

    /// <summary>The parts of the installer's own update, grouped because the screen uses them together.</summary>
    public sealed class SelfUpdateServices
    {
        public SelfUpdateServices(ReleaseVersion installerVersion, UpdateCheck check, UpdatePackage package,
            SelfReplacement replacement, LeftoverCleanup cleanup)
        {
            InstallerVersion = installerVersion;
            Check = check;
            Package = package;
            Replacement = replacement;
            Cleanup = cleanup;
        }

        /// <summary>The version of the mod this installer carries, or null when its payload is damaged.</summary>
        public ReleaseVersion InstallerVersion { get; }
        public UpdateCheck Check { get; }
        public UpdatePackage Package { get; }
        public SelfReplacement Replacement { get; }
        public LeftoverCleanup Cleanup { get; }
    }

    public InstallLog Log { get; }
    public IProcessProbe Processes { get; }
    public SteamLocator Steam { get; }
    public HkmpSettingsFile Settings { get; }
    public ModSettingsFile ModSettings { get; }
    public Diagnostician Diagnostician { get; }
    public Installation.Installer Installer { get; }
    public SelfUpdateServices SelfUpdate { get; }

    public static InstallerServices CreateDefault() =>
        Create(ApiRelease.Official, new HttpDownloader(), new ProcessProbe(), HkmpSettingsFile.DefaultPath());

    public static InstallerServices Create(ApiRelease release, IDownloader downloader, IProcessProbe processes,
        string settingsPath, UpdateSource updateSource = null)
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
        updateSource ??= UpdateSource.Official;
        ReleaseVersion.TryParse(mod.Version, out ReleaseVersion installerVersion);
        var selfUpdate = new SelfUpdateServices(installerVersion, new UpdateCheck(downloader, updateSource, log),
            new UpdatePackage(downloader, updateSource, log), new SelfReplacement(log), new LeftoverCleanup(log));

        return new InstallerServices(log, processes, steam, settings, modSettings, diagnostician, installer, selfUpdate);
    }
}
