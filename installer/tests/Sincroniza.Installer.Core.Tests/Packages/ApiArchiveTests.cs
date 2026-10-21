using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Reading;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Packages
{
    public class ApiArchiveTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "sincroniza-archive-" + Guid.NewGuid().ToString("N"));

        public ApiArchiveTests()
        {
            Directory.CreateDirectory(_folder);
        }

        public void Dispose() => Directory.Delete(_folder, true);

        private string Zip(params (string Name, string Content)[] entries)
        {
            var path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".zip");
            using (var archive = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                foreach (var (name, content) in entries)
                {
                    using (var writer = new StreamWriter(archive.CreateEntry(name).Open()))
                    {
                        writer.Write(content);
                    }
                }
            }

            return path;
        }

        private static ApiRelease ReleaseOf(string name, string content)
        {
            var file = Path.GetTempFileName();
            File.WriteAllText(file, content);
            var hash = Hashing.Sha256(file);
            File.Delete(file);
            return new ApiRelease("v", 1, "u", "z", 0, new Dictionary<string, string> { [name] = hash });
        }

        [Fact]
        public void Extracts_declared_files()
        {
            var staging = Path.Combine(_folder, "out");

            ApiArchive.ExtractVerified(Zip(("a.dll", "A")), ReleaseOf("a.dll", "A"), staging);

            Assert.Equal("A", File.ReadAllText(Path.Combine(staging, "a.dll")));
        }

        [Fact]
        public void Rejects_undeclared_entries_including_path_traversal()
        {
            var zip = Zip(("a.dll", "A"), ("../evil.dll", "X"));

            Assert.Throws<InvalidOperationException>(() =>
                ApiArchive.ExtractVerified(zip, ReleaseOf("a.dll", "A"), Path.Combine(_folder, "out")));
            Assert.False(File.Exists(Path.Combine(_folder, "evil.dll")));
        }

        [Fact]
        public void Rejects_files_with_another_hash()
        {
            Assert.Throws<InvalidOperationException>(() =>
                ApiArchive.ExtractVerified(Zip(("a.dll", "B")), ReleaseOf("a.dll", "A"), Path.Combine(_folder, "out")));
        }

        [Fact]
        public void Rejects_incomplete_archives()
        {
            var release = new ApiRelease("v", 1, "u", "z", 0, new Dictionary<string, string>
            {
                ["a.dll"] = ReleaseOf("a.dll", "A").Files["a.dll"],
                ["b.dll"] = "missing"
            });

            Assert.Throws<InvalidOperationException>(() =>
                ApiArchive.ExtractVerified(Zip(("a.dll", "A")), release, Path.Combine(_folder, "out")));
        }
    }
}
