using System.Threading.Tasks;
using Sincroniza.Installer.Core.Logging;
using Sincroniza.Installer.Core.Tests.Support;
using Sincroniza.Installer.Core.Updates;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Updates;

public class UpdateCheckTests
{
    private static readonly UpdateSource Source = new UpdateSource(FakeReleases.Repository);
    private readonly InstallLog _log = new InstallLog();

    private static ReleaseVersion V(string text)
    {
        ReleaseVersion.TryParse(text, out ReleaseVersion version);
        return version;
    }

    private Task<UpdateCheckResult> Check(FakeWeb web, string current) =>
        new UpdateCheck(web, Source, _log).RunAsync(V(current));

    [Fact]
    public async Task Offers_the_newest_release_above_the_installer()
    {
        FakeWeb web = new FakeWeb().Serve(Source.ReleasesApi,
            FakeReleases.List(FakeReleases.Release("1.1.1b"), FakeReleases.Release("1.1.2b", prerelease: true)));

        UpdateCheckResult result = await Check(web, "1.1.1b");

        Assert.Equal(UpdateCheckOutcome.NewVersion, result.Outcome);
        Assert.Equal("1.1.2b", result.Release.Version.ToString());
        Assert.Equal(new[] { "https://api.github.com/repos/owner/repo/releases" }, web.Requested);
    }

    [Theory]
    [InlineData("1.1.1b")]
    [InlineData("1.1.2b")]
    public async Task Offers_nothing_when_the_installer_is_as_new_or_newer(string current)
    {
        FakeWeb web = new FakeWeb().Serve(Source.ReleasesApi, FakeReleases.List(FakeReleases.Release("1.1.1b")));

        UpdateCheckResult result = await Check(web, current);

        Assert.Equal(UpdateCheckOutcome.UpToDate, result.Outcome);
        Assert.Null(result.Release);
    }

    [Fact]
    public async Task Offers_nothing_when_there_are_no_releases()
    {
        Assert.Equal(UpdateCheckOutcome.UpToDate, (await Check(new FakeWeb().Serve(Source.ReleasesApi, "[]"), "1.1.1b")).Outcome);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{\"message\": \"API rate limit exceeded\"}")]
    [InlineData("<html>")]
    public async Task An_unreachable_or_odd_answer_is_logged_and_does_not_throw(string answer)
    {
        var web = new FakeWeb();
        if (answer != null)
        {
            web.Serve(Source.ReleasesApi, answer);
        }

        UpdateCheckResult result = await Check(web, "1.1.1b");

        Assert.Equal(UpdateCheckOutcome.NoAnswer, result.Outcome);
        Assert.Contains(Source.ReleasesApi, _log.Text);
    }
}
