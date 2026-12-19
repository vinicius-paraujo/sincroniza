using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Visuals;

namespace Sincroniza.Core.Skins;

/// <summary>One version of a catalog entry: its number, the name that sets it apart in a family, and its images.</summary>
public sealed class CatalogVariant
{
    private static readonly string[] Required = { CatalogFile.Knight, CatalogFile.Preview };
    // Many community skins never drew the sprint; without the sheet the game keeps its own for it.
    private static readonly string[] Optional = { CatalogFile.Sprint };

    public int Number { get; set; }
    public Dictionary<string, string> Name { get; set; }
    public List<CatalogFile> Files { get; set; } = new List<CatalogFile>();

    public CatalogFile File(string name) => Files?.FirstOrDefault(file => file.Name == name);

    /// <summary>Whether the variant brings its own sprint sheet.</summary>
    public bool HasSprint => File(CatalogFile.Sprint) != null;

    /// <summary>A variant is usable with each required image once, optional images at most once, all valid.</summary>
    public bool IsValid =>
        Number >= 1 && Number <= SkinChoice.MaxVariant
        && Files != null
        && Required.All(name => Files.Count(file => file.Name == name) == 1)
        && Files.All(file => Required.Contains(file.Name) || Optional.Contains(file.Name))
        && Optional.All(name => Files.Count(file => file.Name == name) <= 1)
        && Files.All(file => file.IsValid)
        && (Name == null || CatalogText.HasEnglish(Name));
}
