using System;
using System.IO;
using Sincroniza.Installer.Core.Packages;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Packages
{
    public class HkmpPackageTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "sincroniza-payload-" + Guid.NewGuid().ToString("N"));

        public HkmpPackageTests() => Directory.CreateDirectory(_folder);

        public void Dispose() => Directory.Delete(_folder, true);

        [Fact]
        public void Shipped_payload_matches_the_pinned_hashes()
        {
            var package = new HkmpPackage();
            foreach (var name in HkmpPackage.Files)
            {
                using (package.Open(name))
                {
                }
            }
        }

        [Fact]
        public void Missing_file_is_reported()
        {
            Assert.Throws<FileNotFoundException>(() => new HkmpPackage(_folder).Open("HKMP.dll"));
        }

        [Fact]
        public void Swapped_file_is_refused()
        {
            File.WriteAllText(Path.Combine(_folder, "HKMP.dll"), "not the shipped build");
            Assert.Throws<InvalidDataException>(() => new HkmpPackage(_folder).Open("HKMP.dll"));
        }
    }
}
