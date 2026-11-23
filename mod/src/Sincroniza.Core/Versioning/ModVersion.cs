namespace Sincroniza.Core.Versioning;

/// <summary>
/// The single source of the mod's version, shared by the client and the server.
/// </summary>
public static class ModVersion
{
    public const int Major = 1;
    public const int Minor = 0;
    public const int Patch = 0;

    /// <summary>The stage of the release: b while Sincroniza is in beta.</summary>
    public const string Label = "b";

    public static readonly SemanticVersion Current = new SemanticVersion(Major, Minor, Patch, Label);

    /// <summary>
    /// The version reported to HKMP. HKMP only accepts a client whose addon version string matches the
    /// server's exactly, so reporting the major number alone lets minor and patch releases play together.
    /// </summary>
    public static string NetworkVersion => Current.Major.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
