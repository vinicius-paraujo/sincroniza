using System.IO;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Installation.Steps
{
    /// <summary>
    /// The backup goes to the game root because anything left inside Mods would be loaded as a second HKMP.
    /// </summary>
    public sealed class BackupHkmpStep : IInstallStep
    {
        public ActionKind Kind => ActionKind.BackupHkmp;

        public Task RunAsync(InstallContext context)
        {
            if (!Directory.Exists(context.Game.Hkmp))
            {
                return Task.CompletedTask;
            }

            var version = context.Facts.HkmpVersion ?? "unknown";
            var backup = Path.Combine(context.Game.Root, $"HKMP-backup-{version}-{context.Stamp}");
            FileOps.CopyFolder(context.Game.Hkmp, backup);
            context.Log.Write(backup, Localizer.Get("log.hkmp.backup", version));
            return Task.CompletedTask;
        }
    }
}
