using System.Text.RegularExpressions;

namespace Sincroniza.Core.Skins;

/// <summary>One image of a variant, as the skins site lists it; the site serves it at /files/&lt;sha256&gt;.png.</summary>
public sealed class CatalogFile
{
    public const string Knight = "Knight.png";
    public const string Sprint = "Sprint.png";
    public const string Preview = "Preview.png";
    public const string Hud = "Hud.png";
    public const string OrbFull = "OrbFull.png";

    private static readonly Regex Digest = new Regex("^[0-9a-f]{64}$");

    public string Name { get; set; }
    public long Bytes { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string Sha256 { get; set; }

    /// <summary>The digest names a file on disk, so only lowercase hexadecimal of the right length is accepted.</summary>
    public bool IsValid => Bytes > 0 && Sha256 != null && Digest.IsMatch(Sha256);
}
