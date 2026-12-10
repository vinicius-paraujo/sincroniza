using System;
using System.Collections.Generic;
using System.Linq;
using Sincroniza.Installer.Core.Tests.Support;
using Sincroniza.Installer.Core.Updates;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Updates;

public class ReleaseFeedTests
{
    private static readonly UpdateSource Source = new UpdateSource("owner/repo");

    [Fact]
    public void Keeps_final_releases_and_pre_releases()
    {
        string json = FakeReleases.List(FakeReleases.Release("1.1.0b", prerelease: true), FakeReleases.Release("1.0.0"));

        IReadOnlyList<AvailableRelease> releases = ReleaseFeed.Parse(json, Source);

        Assert.Equal(new[] { "1.1.0b", "1.0.0" }, releases.Select(r => r.Version.ToString()));
    }

    [Fact]
    public void Newest_is_the_highest_version_not_the_first_listed()
    {
        string json = FakeReleases.List(FakeReleases.Release("1.1.0b"), FakeReleases.Release("1.1.2b"), FakeReleases.Release("1.1.1b"));

        Assert.Equal("1.1.2b", ReleaseFeed.Newest(ReleaseFeed.Parse(json, Source)).Version.ToString());
    }

    [Fact]
    public void Newest_of_nothing_is_null()
    {
        Assert.Null(ReleaseFeed.Newest(ReleaseFeed.Parse("[]", Source)));
    }

    [Fact]
    public void Reads_the_page_and_both_files()
    {
        AvailableRelease release = ReleaseFeed.Parse(FakeReleases.List(FakeReleases.Release("1.1.1b")), Source).Single();

        Assert.Equal("https://github.com/owner/repo/releases/tag/v1.1.1b", release.PageUrl);
        Assert.Equal("https://github.com/owner/repo/releases/download/v1.1.1b/Sincroniza.zip", release.Package.Url);
        Assert.Equal(FakeReleases.PackageHash, release.Package.Sha256);
        Assert.Equal(FakeReleases.ChecksumsHash, release.Checksums.Sha256);
    }

    [Theory]
    [InlineData("\"draft\": true")]
    [InlineData("\"tag_name\": \"1.1.1b\"")]
    [InlineData("\"tag_name\": \"v1.1\"")]
    [InlineData("\"html_url\": \"https://example.com/owner/repo/releases/tag/v1.1.1b\"")]
    [InlineData("\"html_url\": \"https://github.com/other/repo/releases/tag/v1.1.1b\"")]
    public void Ignores_releases_an_update_cannot_use(string change)
    {
        string json = FakeReleases.List(FakeReleases.Release("1.1.1b", change: change));

        Assert.Empty(ReleaseFeed.Parse(json, Source));
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Ignores_releases_with_a_missing_or_foreign_file(bool noChecksums, bool foreignPackage, bool noDigest)
    {
        string json = FakeReleases.List(FakeReleases.Release("1.1.1b", noChecksums: noChecksums,
            packageUrl: foreignPackage ? "https://example.com/Sincroniza.zip" : null, packageDigest: noDigest ? "" : null));

        Assert.Empty(ReleaseFeed.Parse(json, Source));
    }

    [Theory]
    [InlineData("{\"message\": \"API rate limit exceeded\"}")]
    [InlineData("not json")]
    public void Rejects_an_answer_that_is_not_a_list(string json)
    {
        Assert.Throws<FormatException>(() => ReleaseFeed.Parse(json, Source));
    }
}
