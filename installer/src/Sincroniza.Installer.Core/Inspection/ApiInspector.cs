using System.IO;
using System.Linq;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Reading;
using Sincroniza.Installer.Core.Steam;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Inspection
{
    public sealed class ApiInspector
    {
        private const string HooksType = "Modding.ModHooks";

        // The Modding API keeps its build number in a private constant; it is the only reliable version marker.
        private const string VersionField = "_modVersion";

        private readonly ApiRelease _release;
        private readonly InstallLog _log;

        public ApiInspector(ApiRelease release, InstallLog log)
        {
            _release = release;
            _log = log;
        }

        public (ApiStatus Status, int? Version) Inspect(GamePaths game)
        {
            if (!AssemblyConstants.HasType(game.GameAssembly, HooksType))
            {
                _log.Read(game.GameAssembly, Localizer.Get("log.api.none"));
                // Steam's file verification restores the original assembly but leaves the Mods folder behind.
                return (Directory.Exists(game.Mods) ? ApiStatus.RestoredBySteam : ApiStatus.Missing, null);
            }

            var version = AssemblyConstants.Read(game.GameAssembly, HooksType, VersionField) as int?;
            _log.Read(game.GameAssembly, Localizer.Get("log.api.version", version?.ToString() ?? Localizer.Get("common.unknown")));
            if (version != _release.Version)
            {
                return (ApiStatus.OtherVersion, version);
            }

            return (FilesMatchRelease(game) ? ApiStatus.Ok : ApiStatus.Altered, version);
        }

        private bool FilesMatchRelease(GamePaths game)
        {
            var mismatch = _release.Files.FirstOrDefault(file =>
            {
                var path = Path.Combine(game.Managed, file.Key);
                return !File.Exists(path) || Hashing.Sha256(path) != file.Value;
            });

            if (mismatch.Key != null)
            {
                _log.Read(Path.Combine(game.Managed, mismatch.Key), Localizer.Get("log.api.mismatch"));
                return false;
            }

            _log.Read(game.Managed, Localizer.Get("log.api.match", _release.Files.Count));
            return true;
        }
    }
}
