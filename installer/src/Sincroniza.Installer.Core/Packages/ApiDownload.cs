using System;
using System.IO;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Platform;
using Sincroniza.Installer.Core.Reading;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Packages
{
    /// <summary>
    /// Downloads the Modding API to a temporary folder and returns the verified, extracted files.
    /// The archive is checked before extraction so a tampered download never reaches the game folder.
    /// </summary>
    public sealed class ApiDownload
    {
        private readonly IDownloader _downloader;
        private readonly ApiRelease _release;
        private readonly InstallLog _log;

        public ApiDownload(IDownloader downloader, ApiRelease release, InstallLog log)
        {
            _downloader = downloader;
            _release = release;
            _log = log;
        }

        public async Task<string> FetchAsync(string workFolder)
        {
            var zip = Path.Combine(workFolder, "moddingapi.zip");
            await _downloader.DownloadAsync(_release.Url, zip).ConfigureAwait(false);

            var hash = Hashing.Sha256(zip);
            if (hash != _release.ZipSha256)
            {
                File.Delete(zip);
                throw new InvalidOperationException(Localizer.Get("error.api.download.hash", hash));
            }

            _log.Download(_release.Url, Localizer.Get("log.api.downloaded", hash));
            var staging = Path.Combine(workFolder, "api");
            ApiArchive.ExtractVerified(zip, _release, staging);
            return staging;
        }
    }
}
