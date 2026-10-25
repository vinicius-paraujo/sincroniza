using System.IO;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Reading;

namespace Sincroniza.Installer.Core.Installation.Steps
{
    public sealed class InstallModStep : IInstallStep
    {
        private readonly ModPackage _package;

        public InstallModStep(ModPackage package) => _package = package;

        public ActionKind Kind => ActionKind.InstallMod;

        public Task RunAsync(InstallContext context)
        {
            Directory.CreateDirectory(context.Game.Sincroniza);
            foreach (var name in ModPackage.Files)
            {
                var destination = Path.Combine(context.Game.Sincroniza, name);
                context.Transaction.Track(destination);
                using (var source = _package.Open(name))
                using (var target = File.Create(destination))
                    source.CopyTo(target);

                if (Hashing.Sha256(destination) != _package.Sha256(name))
                    throw new InvalidDataException(Localizer.Get("error.mod.verify", name));

                context.Log.Write(destination, Localizer.Get("log.mod.installed", _package.Version));
            }

            return Task.CompletedTask;
        }
    }
}
