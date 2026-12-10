namespace Sincroniza.Core.Versioning;

/// <summary>
/// The single source of the mod's version, shared by the client and the server.
/// </summary>
public static class ModVersion
{
    public const int Major = 1;
    public const int Minor = 1;
    public const int Patch = 1;

    /// <summary>The stage of the release: b while Sincroniza is in beta.</summary>
    public const string Label = "b";

    public static readonly SemanticVersion Current = new SemanticVersion(Major, Minor, Patch, Label);

    /// <summary>
    /// The version reported to HKMP. HKMP only accepts a client whose addon version string matches the
    /// server's exactly. Reporting the major and minor numbers lets patch releases play together, while a minor
    /// release, which may change a packet, keeps apart from copies that still speak the older one.
    /// </summary>
    public static string NetworkVersion => string.Format(
        System.Globalization.CultureInfo.InvariantCulture, "{0}.{1}", Current.Major, Current.Minor);
}
