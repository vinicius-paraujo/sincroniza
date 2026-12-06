using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Visuals;

namespace Sincroniza.Core.Skins;

/// <summary>One version of a catalog entry: its number, the name that sets it apart in a family, and its images.</summary>
public sealed class CatalogVariant
{
    private static readonly string[] Required = { CatalogFile.Knight, CatalogFile.Sprint, CatalogFile.Preview };

    public int Number { get; set; }
    public Dictionary<string, string> Name { get; set; }
    public List<CatalogFile> Files { get; set; } = new List<CatalogFile>();

    public CatalogFile File(string name) => Files?.FirstOrDefault(file => file.Name == name);

    /// <summary>A variant is usable only with each of the three images once, all valid.</summary>
    public bool IsValid =>
        Number >= 1 && Number <= SkinChoice.MaxVariant
        && Files != null && Files.Count == Required.Length
        && Required.All(name => Files.Count(file => file.Name == name) == 1)
        && Files.All(file => file.IsValid)
        && (Name == null || CatalogText.HasEnglish(Name));
}
