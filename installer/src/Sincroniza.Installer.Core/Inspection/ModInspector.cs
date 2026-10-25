using System.IO;
using System.Linq;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Steam;

namespace Sincroniza.Installer.Core.Inspection
{
    public sealed class ModInspector
    {
        private readonly ModPackage _package;

        public ModInspector(ModPackage package) => _package = package;

        public (ModStatus Status, string Version) Inspect(GamePaths game)
        {
            if (!ModPackage.Files.Any(name => File.Exists(Path.Combine(game.Sincroniza, name))))
                return (ModStatus.Missing, null);

            if (!_package.IsInstalledIn(game.Sincroniza))
                return (ModStatus.OtherBuild, ModPackage.ReadVersion(game.Sincroniza));

            return (ModStatus.UpToDate, ModPackage.ReadVersion(game.Sincroniza));
        }
    }
}
