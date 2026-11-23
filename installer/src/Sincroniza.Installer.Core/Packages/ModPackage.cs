using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Reading;

namespace Sincroniza.Installer.Core.Packages;

public sealed class ModPackage
{
    public static IReadOnlyList<string> Files { get; } = new[]
    {
        "Sincroniza.Client.dll", "Sincroniza.Core.dll", "Sincroniza.Protocol.dll", "Sincroniza.Server.dll"
    };

    private static readonly IReadOnlyDictionary<string, string> Hashes = typeof(ModPackage).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Where(a => a.Key.StartsWith("Payload.", StringComparison.Ordinal))
        .ToDictionary(a => a.Key.Substring("Payload.".Length), a => a.Value.ToLowerInvariant());

    private readonly string _folder;

    public ModPackage() : this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, HkmpPackage.FolderName)) { }

    public ModPackage(string folder) => _folder = folder;

    public string Version => File.Exists(Path.Combine(_folder, "Sincroniza.Core.dll")) &&
        Hashing.Sha256(Path.Combine(_folder, "Sincroniza.Core.dll")) == Sha256("Sincroniza.Core.dll")
            ? ReadVersion(_folder) : null;

    public string Sha256(string name) => Hashes[name];

    public Stream Open(string name)
    {
        string path = Path.Combine(_folder, name);
        if (!File.Exists(path))
            throw new FileNotFoundException(Localizer.Get("error.mod.missing.payload", name), path);
        if (Hashing.Sha256(path) != Sha256(name))
            throw new InvalidDataException(Localizer.Get("error.mod.tampered.payload", name));
        return File.OpenRead(path);
    }

    public bool IsInstalledIn(string folder) => Files.All(name =>
        File.Exists(Path.Combine(folder, name)) && Hashing.Sha256(Path.Combine(folder, name)) == Sha256(name));

    public static string ReadVersion(string folder)
    {
        string path = Path.Combine(folder, "Sincroniza.Core.dll");
        const string type = "Sincroniza.Core.Versioning.ModVersion";
        int? major = AssemblyConstants.Read(path, type, "Major") as int?;
        int? minor = AssemblyConstants.Read(path, type, "Minor") as int?;
        int? patch = AssemblyConstants.Read(path, type, "Patch") as int?;
        // Builds before the beta have no label; the stage label, when present, follows the patch number.
        string label = AssemblyConstants.Read(path, type, "Label") as string ?? "";
        return major.HasValue && minor.HasValue && patch.HasValue ? $"{major}.{minor}.{patch}{label}" : null;
    }
}
