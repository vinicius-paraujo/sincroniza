using System.Threading.Tasks;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Settings;

namespace Sincroniza.Installer.Core.Installation.Steps
{
    /// <summary>
    /// Without Full Synchronisation HKMP behaves like 2.x and syncs nothing but players, which defeats the mod.
    /// </summary>
    public sealed class EnableFullSyncStep : IInstallStep
    {
        private readonly HkmpSettingsFile _settings;

        public EnableFullSyncStep(HkmpSettingsFile settings)
        {
            _settings = settings;
        }

        public ActionKind Kind => ActionKind.EnableFullSync;

        public Task RunAsync(InstallContext context)
        {
            var options = _settings.Read();
            options.FullSynchronisation = true;
            _settings.Write(options, context.Transaction);
            return Task.CompletedTask;
        }
    }
}
