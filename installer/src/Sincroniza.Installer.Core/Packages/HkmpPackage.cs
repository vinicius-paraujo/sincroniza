using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sincroniza.Installer.Core.Reading;
using Sincroniza.Installer.Core.Localization;

namespace Sincroniza.Installer.Core.Packages
{
    /// <summary>
    /// The HKMP build shipped next to the installer. HKMP 3.0.0 has no official release, so it cannot be downloaded.
    /// </summary>
    /// <remarks>
    /// The files stay loose in a folder instead of inside the executable: an exe that carries and unpacks other
    /// binaries is what antivirus heuristics flag as a dropper. Pinned hashes keep a swapped file from being installed.
    /// </remarks>
    public sealed class HkmpPackage
    {
        public const string Version = "3.0.0";
        public const string FolderName = "payload";

        private static readonly IReadOnlyDictionary<string, string> Pinned = new Dictionary<string, string>
        {
            ["HKMP.dll"] = "616a50595e2560eef7b627079499023a79b2cf38598e5c52290c4205947e8ea3",
            ["BouncyCastle.Cryptography.dll"] = "3d7ced058d7264036323f8cfd87d3203761b5fe45dfddf1ebce069c1e36b81b8",
        };

        public static IReadOnlyList<string> Files { get; } = Pinned.Keys.ToArray();

        private readonly string _folder;

        public HkmpPackage()
            : this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, FolderName))
        {
        }

        public HkmpPackage(string folder) => _folder = folder;

        public Stream Open(string fileName)
        {
            var path = Path.Combine(_folder, fileName);
            if (!File.Exists(path))
                throw new FileNotFoundException(Localizer.Get("error.hkmp.missing.payload", fileName, FolderName), path);
            if (Hashing.Sha256(path) != Pinned[fileName])
                throw new InvalidDataException(Localizer.Get("error.hkmp.tampered.payload", fileName));
            return File.OpenRead(path);
        }

        public string Sha256(string fileName) => Pinned[fileName];

        public bool IsInstalledIn(string hkmpFolder) =>
            Files.All(name =>
            {
                var path = Path.Combine(hkmpFolder, name);
                return File.Exists(path) && Hashing.Sha256(path) == Sha256(name);
            });
    }
}
