namespace Sincroniza.Client.Skins;

/// <summary>Where the skins site lives and how the mod presents itself to it.</summary>
internal static class SkinSite
{
    public const string Origin = "https://skins.markineo.com.br";
    public const string Catalog = Origin + "/skins";
    public static string File(string sha256) => $"{Origin}/files/{sha256}.png";
    public static string UserAgent => "Sincroniza/" + Sincroniza.Core.Versioning.ModVersion.Current;
    public const int TimeoutMilliseconds = 15000;
}
