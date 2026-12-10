using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace Sincroniza.Installer.Core.Tests.Support;

/// <summary>Builds answers in the shape of GitHub's list of releases for the repository owner/repo.</summary>
internal static class FakeReleases
{
    public const string Repository = "owner/repo";
    public static readonly string PackageHash = new string('1', 64);
    public static readonly string ChecksumsHash = new string('2', 64);

    public static string List(params Dictionary<string, object>[] releases) => new JavaScriptSerializer().Serialize(releases);

    /// <param name="change">A JSON member, such as "draft": true, that replaces the default one.</param>
    public static Dictionary<string, object> Release(string version, bool prerelease = false, string change = null,
        bool noChecksums = false, string packageUrl = null, string packageDigest = null,
        string packageHash = null, string checksumsHash = null)
    {
        string download = $"https://github.com/{Repository}/releases/download/v{version}/";
        var assets = new List<object>
        {
            Asset("Sincroniza.zip", packageUrl ?? download + "Sincroniza.zip", packageDigest ?? "sha256:" + (packageHash ?? PackageHash))
        };
        if (!noChecksums)
        {
            assets.Add(Asset("SHA256SUMS.txt", download + "SHA256SUMS.txt", "sha256:" + (checksumsHash ?? ChecksumsHash)));
        }

        var release = new Dictionary<string, object>
        {
            ["tag_name"] = "v" + version,
            ["html_url"] = $"https://github.com/{Repository}/releases/tag/v{version}",
            ["draft"] = false,
            ["prerelease"] = prerelease,
            ["assets"] = assets
        };

        if (change != null)
        {
            foreach (KeyValuePair<string, object> member in new JavaScriptSerializer().Deserialize<Dictionary<string, object>>("{" + change + "}"))
            {
                release[member.Key] = member.Value;
            }
        }

        return release;
    }

    private static Dictionary<string, object> Asset(string name, string url, string digest) => new Dictionary<string, object>
    {
        ["name"] = name,
        ["browser_download_url"] = url,
        ["digest"] = digest
    };
}
