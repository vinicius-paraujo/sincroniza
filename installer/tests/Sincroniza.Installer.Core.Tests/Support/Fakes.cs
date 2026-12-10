using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Platform;

namespace Sincroniza.Installer.Core.Tests.Support;

internal sealed class FakeProcessProbe : IProcessProbe
{
    private readonly HashSet<string> _running;

    public FakeProcessProbe(params string[] running)
    {
        _running = new HashSet<string>(running);
    }

    public bool IsRunning(string processName) => _running.Contains(processName);
}

/// <summary>Serves a local file instead of the network, and counts calls so tests can assert no download happened.</summary>
internal sealed class FakeDownloader : IDownloader
{
    private readonly string _source;

    public FakeDownloader(string source)
    {
        _source = source;
    }

    public int Calls { get; private set; }

    public Task DownloadAsync(string url, string destinationPath, IProgress<double> progress = null)
    {
        Calls++;
        File.Copy(_source, destinationPath, true);
        return Task.CompletedTask;
    }

    public Task<string> ReadTextAsync(string url) => throw new HttpRequestException("No network in tests.");
}

/// <summary>
/// Serves fixed answers by address, and fails for any other address, so a test proves which addresses were used.
/// </summary>
internal sealed class FakeWeb : IDownloader
{
    private readonly Dictionary<string, byte[]> _answers = new Dictionary<string, byte[]>();

    public List<string> Requested { get; } = new List<string>();

    public FakeWeb Serve(string url, string text) => Serve(url, Encoding.UTF8.GetBytes(text));

    public FakeWeb Serve(string url, byte[] content)
    {
        _answers[url] = content;
        return this;
    }

    public Task DownloadAsync(string url, string destinationPath, IProgress<double> progress = null)
    {
        File.WriteAllBytes(destinationPath, Answer(url));
        progress?.Report(1);
        return Task.CompletedTask;
    }

    public Task<string> ReadTextAsync(string url) => Task.FromResult(Encoding.UTF8.GetString(Answer(url)));

    private byte[] Answer(string url)
    {
        Requested.Add(url);
        return _answers.TryGetValue(url, out byte[] content) ? content : throw new HttpRequestException("404 " + url);
    }
}
