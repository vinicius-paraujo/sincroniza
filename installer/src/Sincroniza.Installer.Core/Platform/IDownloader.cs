using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace Sincroniza.Installer.Core.Platform;

public interface IDownloader
{
    /// <param name="progress">Receives the downloaded fraction, from 0 to 1, when the server reports the size.</param>
    Task DownloadAsync(string url, string destinationPath, IProgress<double> progress = null);

    Task<string> ReadTextAsync(string url);
}

public sealed class HttpDownloader : IDownloader
{
    private const int BufferSize = 81920;

    // One client for the whole session, as HttpClient is meant to be used. GitHub's API refuses requests without a
    // User-Agent; this one names the program and nothing about the player.
    private static readonly Lazy<HttpClient> Client = new Lazy<HttpClient>(() =>
    {
        // .NET Framework 4.7.2 can still default to TLS 1.0, which GitHub rejects.
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Sincroniza-Installer");
        return client;
    });

    public async Task DownloadAsync(string url, string destinationPath, IProgress<double> progress = null)
    {
        using (HttpResponseMessage response = await Client.Value.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
        {
            response.EnsureSuccessStatusCode();
            long? total = response.Content.Headers.ContentLength;
            using (Stream source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using (FileStream target = File.Create(destinationPath))
            {
                byte[] buffer = new byte[BufferSize];
                long done = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, 0, buffer.Length).ConfigureAwait(false)) > 0)
                {
                    await target.WriteAsync(buffer, 0, read).ConfigureAwait(false);
                    done += read;
                    if (total > 0)
                    {
                        progress?.Report((double)done / total.Value);
                    }
                }
            }
        }
    }

    public async Task<string> ReadTextAsync(string url)
    {
        using (HttpResponseMessage response = await Client.Value.GetAsync(url).ConfigureAwait(false))
        {
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        }
    }
}
