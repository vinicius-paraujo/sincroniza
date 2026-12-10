namespace Sincroniza.Installer.Core.Updates;

/// <summary>A published file of a release, with the SHA-256 that GitHub reports for it.</summary>
public sealed class ReleaseAsset
{
    public ReleaseAsset(string url, string sha256)
    {
        Url = url;
        Sha256 = sha256;
    }

    public string Url { get; }
    public string Sha256 { get; }
}

/// <summary>A release the installer could update to: its version, its page and the two files an update needs.</summary>
public sealed class AvailableRelease
{
    public const string PackageName = "Sincroniza.zip";
    public const string ChecksumsName = "SHA256SUMS.txt";

    public AvailableRelease(ReleaseVersion version, string pageUrl, ReleaseAsset package, ReleaseAsset checksums)
    {
        Version = version;
        PageUrl = pageUrl;
        Package = package;
        Checksums = checksums;
    }

    public ReleaseVersion Version { get; }
    public string PageUrl { get; }
    public ReleaseAsset Package { get; }
    public ReleaseAsset Checksums { get; }
}
