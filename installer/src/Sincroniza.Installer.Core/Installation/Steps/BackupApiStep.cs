using System.IO;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Installation.Steps
{
    public sealed class BackupApiStep : IInstallStep
    {
        private readonly ApiRelease _release;

        public BackupApiStep(ApiRelease release)
        {
            _release = release;
        }

        public ActionKind Kind => ActionKind.BackupApi;

        public Task RunAsync(InstallContext context)
        {
            var backup = Path.Combine(context.Game.Managed, $"Sincroniza-backup-{context.Stamp}");
            Directory.CreateDirectory(backup);
            foreach (var name in _release.Files.Keys)
            {
                var current = Path.Combine(context.Game.Managed, name);
                if (File.Exists(current))
                {
                    File.Copy(current, Path.Combine(backup, name), true);
                }
            }

            context.Log.Write(backup, Localizer.Get("log.api.backup"));
            return Task.CompletedTask;
        }
    }
}
