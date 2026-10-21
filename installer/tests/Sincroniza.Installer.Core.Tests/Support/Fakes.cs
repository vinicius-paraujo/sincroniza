using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Platform;

namespace Sincroniza.Installer.Core.Tests.Support
{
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

        public Task DownloadAsync(string url, string destinationPath)
        {
            Calls++;
            File.Copy(_source, destinationPath, true);
            return Task.CompletedTask;
        }
    }
}
