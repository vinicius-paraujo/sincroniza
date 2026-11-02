using System.IO;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Reading;
using Sincroniza.Installer.Core.Steam;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Inspection
{
    public sealed class HkmpInspector
    {
        private readonly HkmpPackage _package;
        private readonly InstallLog _log;

        public HkmpInspector(HkmpPackage package, InstallLog log)
        {
            _package = package;
            _log = log;
        }

        public (HkmpStatus Status, string Version) Inspect(GamePaths game)
        {
            if (!File.Exists(game.HkmpAssembly))
            {
                return (HkmpStatus.Missing, null);
            }

            var version = AssemblyConstants.Read(game.HkmpAssembly, "Hkmp.Version", "String") as string;
            _log.Read(game.HkmpAssembly, new Message("log.hkmp.version", (object) version ?? new Message("common.unknown")));

            if (version == HkmpPackage.Version && _package.IsInstalledIn(game.Hkmp))
            {
                return (HkmpStatus.UpToDate, version);
            }

            // Any 2.x release shares the addon API with 3.0.0, so it can be upgraded without asking.
            var isOld = version != null && version.StartsWith("2.") || _package.IsPreviousBuild(game.Hkmp);
            return (isOld ? HkmpStatus.Old : HkmpStatus.Unknown, version);
        }
    }
}
