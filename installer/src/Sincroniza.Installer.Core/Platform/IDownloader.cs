using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace Sincroniza.Installer.Core.Platform
{
    public interface IDownloader
    {
        Task DownloadAsync(string url, string destinationPath);
    }

    public sealed class HttpDownloader : IDownloader
    {
        public async Task DownloadAsync(string url, string destinationPath)
        {
            // .NET Framework 4.7.2 can still default to TLS 1.0, which GitHub rejects.
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            using (var client = new HttpClient())
            using (var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                using (var source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var target = File.Create(destinationPath))
                {
                    await source.CopyToAsync(target).ConfigureAwait(false);
                }
            }
        }
    }
}
