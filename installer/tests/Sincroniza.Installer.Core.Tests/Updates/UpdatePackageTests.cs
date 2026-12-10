using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Tests.Support;
using Sincroniza.Installer.Core.Updates;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Updates;

public class UpdatePackageTests : IDisposable
{
    private const string Download = "https://github.com/owner/repo/releases/download/v1.1.2b/";
    private static readonly UpdateSource Source = new UpdateSource(FakeReleases.Repository);

    private readonly string _work = Path.Combine(Path.GetTempPath(), "sincroniza-update-" + Guid.NewGuid().ToString("N"));
    private readonly FakeWeb _web = new FakeWeb();

    private readonly Dictionary<string, string> _files = new Dictionary<string, string>
    {
        ["Sincroniza/Sincroniza.exe"] = "new exe",
        ["Sincroniza/payload/Sincroniza.Core.dll"] = "new core"
    };

    public UpdatePackageTests()
    {
        Directory.CreateDirectory(_work);
    }

    public void Dispose() => Directory.Delete(_work, true);

    private static string Sha256(byte[] content)
    {
        using (var sha = SHA256.Create())
        {
            return string.Concat(sha.ComputeHash(content).Select(b => b.ToString("x2")));
        }
    }

    private static byte[] Zip(IEnumerable<KeyValuePair<string, string>> entries)
    {
        using (var memory = new MemoryStream())
        {
            using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, true))
            {
                foreach (KeyValuePair<string, string> entry in entries)
                {
                    using (var writer = new StreamWriter(archive.CreateEntry(entry.Key).Open()))
                    {
                        writer.Write(entry.Value);
                    }
                }
            }

            return memory.ToArray();
        }
    }

    /// <summary>
    /// Publishes a release. The checksum file always lists the honest files; each argument tampers with one part.
    /// </summary>
    /// <param name="listTamperedZip">Whether the checksum file lists the tampered zip, as an attacker who also
    /// replaced the checksum file would; otherwise it keeps the honest zip's hash.</param>
    private AvailableRelease Publish(Action<Dictionary<string, string>> tamperZip = null, bool listTamperedZip = true,
        string packageUrl = Download + "Sincroniza.zip", string apiPackageHash = null)
    {
        var shipped = new Dictionary<string, string>(_files);
        tamperZip?.Invoke(shipped);
        byte[] zip = Zip(shipped);
        byte[] honestZip = Zip(_files);

        var lines = _files.Select(f => $"{Sha256(Encoding.UTF8.GetBytes(f.Value))}  {f.Key}").ToList();
        lines.Add($"{Sha256(listTamperedZip ? zip : honestZip)}  Sincroniza.zip");
        string checksums = string.Join("\n", lines) + "\n";

        _web.Serve(Download + "Sincroniza.zip", zip).Serve(Download + "SHA256SUMS.txt", checksums);
        return new AvailableRelease(null, "page",
            new ReleaseAsset(packageUrl, apiPackageHash ?? Sha256(zip)),
            new ReleaseAsset(Download + "SHA256SUMS.txt", Sha256(Encoding.UTF8.GetBytes(checksums))));
    }

    private Task<string> Prepare(AvailableRelease release) =>
        new UpdatePackage(_web, Source, new InstallLog()).PrepareAsync(release, _work, null);

    [Fact]
    public async Task Leaves_the_verified_installer_files_in_the_work_folder()
    {
        string staging = await Prepare(Publish());

        Assert.Equal("new exe", File.ReadAllText(Path.Combine(staging, "Sincroniza.exe")));
        Assert.Equal("new core", File.ReadAllText(Path.Combine(staging, "payload", "Sincroniza.Core.dll")));
    }

    [Fact]
    public async Task Refuses_an_address_outside_the_releases_before_downloading()
    {
        AvailableRelease release = Publish(packageUrl: "https://example.com/Sincroniza.zip");

        await Assert.ThrowsAsync<InvalidDataException>(() => Prepare(release));
        Assert.DoesNotContain("https://example.com/Sincroniza.zip", _web.Requested);
    }

    [Fact]
    public async Task A_failed_download_is_reported_as_a_failed_update()
    {
        AvailableRelease release = Publish(packageUrl: Download + "missing.zip");

        await Assert.ThrowsAsync<InvalidDataException>(() => Prepare(release));
    }

    [Fact]
    public async Task Refuses_a_zip_that_differs_from_the_hash_github_reports()
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => Prepare(Publish(apiPackageHash: new string('0', 64))));
    }

    [Fact]
    public async Task Refuses_a_zip_that_differs_from_the_checksum_file()
    {
        // GitHub's hash matches the tampered zip, but the checksum file still lists the honest one.
        AvailableRelease release = Publish(tamperZip: files => files["Sincroniza/Sincroniza.exe"] = "evil", listTamperedZip: false);

        await Assert.ThrowsAsync<InvalidDataException>(() => Prepare(release));
    }

    [Fact]
    public async Task Refuses_a_checksum_file_that_differs_from_the_hash_github_reports()
    {
        AvailableRelease release = Publish();
        _web.Serve(Download + "SHA256SUMS.txt", "changed after publishing");

        await Assert.ThrowsAsync<InvalidDataException>(() => Prepare(release));
    }

    [Fact]
    public async Task Refuses_a_file_that_differs_from_its_listed_hash()
    {
        AvailableRelease release = Publish(tamperZip: files => files["Sincroniza/payload/Sincroniza.Core.dll"] = "evil");

        await Assert.ThrowsAsync<InvalidDataException>(() => Prepare(release));
    }

    [Theory]
    [InlineData("Sincroniza/extra.dll")]
    [InlineData("Sincroniza/../../evil.dll")]
    [InlineData("outside.dll")]
    public async Task Refuses_an_unlisted_entry(string entry)
    {
        AvailableRelease release = Publish(tamperZip: files => files[entry] = "x");

        await Assert.ThrowsAsync<InvalidDataException>(() => Prepare(release));
        Assert.False(File.Exists(Path.GetFullPath(Path.Combine(_work, "..", "evil.dll"))));
    }

    [Fact]
    public async Task Refuses_a_listed_entry_that_escapes_the_work_folder()
    {
        _files["Sincroniza/../../evil.dll"] = "x";
        AvailableRelease release = Publish();

        await Assert.ThrowsAsync<InvalidDataException>(() => Prepare(release));
        Assert.False(File.Exists(Path.GetFullPath(Path.Combine(_work, "..", "evil.dll"))));
    }

    [Fact]
    public async Task Refuses_a_package_missing_a_listed_file()
    {
        AvailableRelease release = Publish(tamperZip: files => files.Remove("Sincroniza/payload/Sincroniza.Core.dll"));

        await Assert.ThrowsAsync<InvalidDataException>(() => Prepare(release));
    }

    [Fact]
    public async Task Refuses_a_package_without_the_installer()
    {
        _files.Remove("Sincroniza/Sincroniza.exe");

        await Assert.ThrowsAsync<InvalidDataException>(() => Prepare(Publish()));
    }
}
