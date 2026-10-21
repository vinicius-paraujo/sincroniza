using System.Threading.Tasks;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Packages;

namespace Sincroniza.Installer.Core.Installation.Steps
{
    public sealed class DownloadApiStep : IInstallStep
    {
        private readonly ApiDownload _download;

        public DownloadApiStep(ApiDownload download)
        {
            _download = download;
        }

        public ActionKind Kind => ActionKind.DownloadApi;

        public async Task RunAsync(InstallContext context)
        {
            context.ApiStagingFolder = await _download.FetchAsync(context.WorkFolder).ConfigureAwait(false);
        }
    }
}
