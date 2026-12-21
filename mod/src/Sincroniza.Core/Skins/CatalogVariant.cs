using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Visuals;

namespace Sincroniza.Core.Skins;

/// <summary>One version of a catalog entry: its number, the name that sets it apart in a family, and its images.</summary>
public sealed class CatalogVariant
{
    public int Number { get; set; }
    public Dictionary<string, string> Name { get; set; }
    public List<CatalogFile> Files { get; set; } = new List<CatalogFile>();

    public CatalogFile File(string name) => Files?.FirstOrDefault(file => file.Name == name);

    /// <summary>Whether the variant brings its own sprint sheet.</summary>
    public bool HasSprint => File(CatalogFile.Sprint) != null;

    /// <summary>A variant is usable when its images are the ones its kind allows, all valid.</summary>
    public bool IsValidFor(CatalogKind kind) =>
        Number >= 1 && Number <= SkinChoice.MaxVariant
        && Files != null
        && kind.Fits(Files)
        && Files.All(file => file.IsValid)
        && (Name == null || CatalogText.HasEnglish(Name));
}
