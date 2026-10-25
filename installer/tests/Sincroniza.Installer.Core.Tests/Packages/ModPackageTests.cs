using System;
using System.IO;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Reading;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Packages
{
    public sealed class ModPackageTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "sincroniza-payload-" + Guid.NewGuid().ToString("N"));

        public ModPackageTests() => Directory.CreateDirectory(_folder);

        public void Dispose() => Directory.Delete(_folder, true);

        [Fact]
        public void Build_pins_the_payload_it_copies()
        {
            var package = new ModPackage();
            foreach (var name in ModPackage.Files)
            {
                using (var source = package.Open(name))
                using (var target = File.Create(Path.Combine(_folder, name)))
                    source.CopyTo(target);

                Assert.Equal(package.Sha256(name), Hashing.Sha256(Path.Combine(_folder, name)));
            }

            Assert.True(package.IsInstalledIn(_folder));
            Assert.True(Version.TryParse(package.Version, out _));
            Assert.Equal(package.Version, ModPackage.ReadVersion(_folder));
        }

        [Theory]
        [InlineData("Sincroniza.Client.dll")]
        [InlineData("Sincroniza.Core.dll")]
        [InlineData("Sincroniza.Protocol.dll")]
        [InlineData("Sincroniza.Server.dll")]
        public void Rejects_a_different_payload(string name)
        {
            File.WriteAllText(Path.Combine(_folder, name), "different build");

            Assert.Throws<InvalidDataException>(() => new ModPackage(_folder).Open(name));
        }

        [Fact]
        public void Missing_payload_is_not_silently_installed()
        {
            Assert.Throws<FileNotFoundException>(() => new ModPackage(_folder).Open("Sincroniza.Client.dll"));
        }
    }
}
