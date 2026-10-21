using System;
using System.IO;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Installation.Steps
{
    public sealed class InstallApiStep : IInstallStep
    {
        public ActionKind Kind => ActionKind.InstallApi;

        public Task RunAsync(InstallContext context)
        {
            if (context.ApiStagingFolder == null)
            {
                throw new InvalidOperationException(Localizer.Get("error.api.not.downloaded"));
            }

            foreach (var file in Directory.GetFiles(context.ApiStagingFolder))
            {
                var destination = Path.Combine(context.Game.Managed, Path.GetFileName(file));
                FileOps.CopyTracked(file, destination, context, Localizer.Get("log.api.installed"));
            }

            return Task.CompletedTask;
        }
    }
}
