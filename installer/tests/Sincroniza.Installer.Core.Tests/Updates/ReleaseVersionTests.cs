using Sincroniza.Installer.Core.Updates;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Updates;

public class ReleaseVersionTests
{
    private static ReleaseVersion V(string text)
    {
        Assert.True(ReleaseVersion.TryParse(text, out ReleaseVersion version), text);
        return version;
    }

    [Theory]
    [InlineData("1.1.1b", "1.1.0b")]
    [InlineData("1.2.0b", "1.1.9b")]
    [InlineData("2.0.0b", "1.9.9")]
    [InlineData("1.1.10b", "1.1.9b")]
    [InlineData("1.2.0", "1.2.0b")]
    [InlineData("1.2.0rc", "1.2.0b")]
    public void Orders_by_numbers_then_by_stage(string newer, string older)
    {
        Assert.True(V(newer).IsNewerThan(V(older)));
        Assert.False(V(older).IsNewerThan(V(newer)));
    }

    [Fact]
    public void Same_version_is_not_newer()
    {
        Assert.False(V("1.1.0b").IsNewerThan(V("1.1.0b")));
    }

    [Theory]
    [InlineData("1.1.0b")]
    [InlineData("1.2.3")]
    public void Prints_what_it_read(string text)
    {
        Assert.Equal(text, V(text).ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1.1")]
    [InlineData("1.1.0.0")]
    [InlineData("1.1.b")]
    [InlineData("1.1.0B")]
    [InlineData("1.1.0-b")]
    [InlineData("v1.1.0b")]
    [InlineData("1.-1.0")]
    public void Rejects_other_formats(string text)
    {
        Assert.False(ReleaseVersion.TryParse(text, out _));
    }
}
