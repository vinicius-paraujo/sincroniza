using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Sincroniza.Installer.Core.Domain;
using Sincroniza.Installer.Core.Packages;
using Sincroniza.Installer.Core.Reading;
using Sincroniza.Installer.Core.Steam;

namespace Sincroniza.Installer.Core.Tests.Support
{
    /// <summary>
    /// A disposable game folder plus a matching fake Modding API release. The default layout is Steam's;
    /// the root and data folder names can be changed to mimic other stores.
    /// </summary>
    internal sealed class FakeGame : IDisposable
    {
        public const string GameVersion = "1.5.78.11833";
        public const int ApiVersion = 77;

        private readonly string _sandbox;

        public FakeGame(string relativeRoot = @"steamapps\common\Hollow Knight", string dataFolder = "hollow_knight_Data",
            string executable = "hollow_knight.exe")
        {
            _sandbox = Path.Combine(Path.GetTempPath(), "sincroniza-tests-" + Guid.NewGuid().ToString("N"));
            var root = Path.Combine(_sandbox, relativeRoot);
            Directory.CreateDirectory(Path.Combine(root, dataFolder, "Managed"));
            File.WriteAllText(Path.Combine(root, executable), "");
            Paths = new GamePaths(root);
            SettingsPath = Path.Combine(_sandbox, "LocalLow", "HkmpMod.GlobalSettings.json");
            ApiZip = Path.Combine(_sandbox, "api.zip");

            Directory.CreateDirectory(Paths.Managed);
            FakeAssemblies.GameAssembly(Paths.GameAssembly, GameVersion, null);
            File.WriteAllText(Path.Combine(Paths.Managed, "mscorlib.dll"), "original mscorlib");
            Release = BuildRelease();
        }

        public GamePaths Paths { get; }
        public string SettingsPath { get; }
        public string ApiZip { get; }
        public ApiRelease Release { get; }

        public FakeGame WithGameVersion(string version)
        {
            FakeAssemblies.GameAssembly(Paths.GameAssembly, version, null);
            return this;
        }

        public FakeGame WithApiInstalled(int version = ApiVersion)
        {
            using (var zip = ZipFile.OpenRead(ApiZip))
            {
                foreach (var entry in zip.Entries)
                {
                    entry.ExtractToFile(Path.Combine(Paths.Managed, entry.FullName), true);
                }
            }

            if (version != ApiVersion)
            {
                FakeAssemblies.GameAssembly(Paths.GameAssembly, GameVersion, version);
            }

            Directory.CreateDirectory(Paths.Mods);
            return this;
        }

        public FakeGame WithModsFolderOnly()
        {
            Directory.CreateDirectory(Paths.Mods);
            return this;
        }

        public FakeGame WithHkmp(string version)
        {
            Directory.CreateDirectory(Paths.Hkmp);
            FakeAssemblies.HkmpAssembly(Paths.HkmpAssembly, version);
            File.WriteAllText(Path.Combine(Paths.Hkmp, "whitelist.json"), "{\"user\":\"kept\"}");
            return this;
        }

        public FakeGame WithEmbeddedHkmp()
        {
            Directory.CreateDirectory(Paths.Hkmp);
            var package = new HkmpPackage();
            foreach (var name in HkmpPackage.Files)
            {
                using (var source = package.Open(name))
                using (var target = File.Create(Path.Combine(Paths.Hkmp, name)))
                {
                    source.CopyTo(target);
                }
            }

            return this;
        }

        public FakeGame WithSettings(string json)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            File.WriteAllText(SettingsPath, json);
            return this;
        }

        public FakeGame WithEmbeddedMod()
        {
            Directory.CreateDirectory(Paths.Sincroniza);
            var package = new ModPackage();
            foreach (var name in ModPackage.Files)
            {
                using (var source = package.Open(name))
                using (var target = File.Create(Path.Combine(Paths.Sincroniza, name)))
                    source.CopyTo(target);
            }

            return this;
        }

        public void Dispose()
        {
            foreach (var file in Directory.GetFiles(_sandbox, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(_sandbox, true);
        }

        /// <summary>
        /// The fake API is a modded game assembly plus one extra file, which is enough to exercise
        /// hashing, extraction and the "API restored by Steam" path.
        /// </summary>
        private ApiRelease BuildRelease()
        {
            var staging = Path.Combine(_sandbox, "api-staging");
            Directory.CreateDirectory(staging);
            FakeAssemblies.GameAssembly(Path.Combine(staging, "Assembly-CSharp.dll"), GameVersion, ApiVersion);
            File.WriteAllText(Path.Combine(staging, "mscorlib.dll"), "modding api mscorlib");
            File.WriteAllText(Path.Combine(staging, "MMHOOK_Assembly-CSharp.dll"), "hooks");

            ZipFile.CreateFromDirectory(staging, ApiZip);
            var files = Directory.GetFiles(staging).ToDictionary(Path.GetFileName, Hashing.Sha256);
            Directory.Delete(staging, true);

            return new ApiRelease(GameVersion, ApiVersion, "https://example.invalid/api.zip", Hashing.Sha256(ApiZip),
                new FileInfo(ApiZip).Length, new Dictionary<string, string>(files));
        }
    }
}
