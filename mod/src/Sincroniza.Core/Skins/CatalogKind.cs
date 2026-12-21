using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Skins;

/// <summary>A kind of catalog entry and the images each of its variants may bring.</summary>
public sealed class CatalogKind
{
    public const string KnightName = "knight";
    public const string HudName = "hud";

    // Many community skins never drew the sprint; without the sheet the game keeps its own for it.
    public static readonly CatalogKind Knight = new CatalogKind(
        KnightName, new[] { CatalogFile.Knight, CatalogFile.Preview }, new[] { CatalogFile.Sprint }, new string[0]);

    // A HUD may redraw the frame atlas, the soul orb or both; what it leaves out stays the game's own.
    public static readonly CatalogKind Hud = new CatalogKind(
        HudName, new[] { CatalogFile.Preview }, new[] { CatalogFile.Hud, CatalogFile.OrbFull },
        new[] { CatalogFile.Hud, CatalogFile.OrbFull });

    private static readonly CatalogKind[] Known = { Knight, Hud };

    private CatalogKind(string name, string[] required, string[] optional, string[] atLeastOne)
    {
        Name = name;
        Required = required;
        Optional = optional;
        AtLeastOne = atLeastOne;
    }

    public string Name { get; }
    public IReadOnlyList<string> Required { get; }
    public IReadOnlyList<string> Optional { get; }

    /// <summary>Of these, a variant brings at least one; empty when nothing beyond the required is needed.</summary>
    public IReadOnlyList<string> AtLeastOne { get; }

    /// <summary>The kind with this name, or null for one the mod does not know yet.</summary>
    public static CatalogKind Named(string name) => Known.FirstOrDefault(kind => kind.Name == name);

    /// <summary>Each required image once, optional images at most once, nothing else, and one of AtLeastOne.</summary>
    public bool Fits(IReadOnlyCollection<CatalogFile> files)
    {
        int Count(string name) => files.Count(file => file.Name == name);
        return Required.All(name => Count(name) == 1)
            && files.All(file => Required.Contains(file.Name) || Optional.Contains(file.Name))
            && Optional.All(name => Count(name) <= 1)
            && (AtLeastOne.Count == 0 || AtLeastOne.Any(name => Count(name) == 1));
    }
}
