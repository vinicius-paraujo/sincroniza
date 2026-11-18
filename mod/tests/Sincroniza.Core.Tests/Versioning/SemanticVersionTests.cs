using Sincroniza.Core.Versioning;
using Xunit;

namespace Sincroniza.Core.Tests.Versioning
{
    public class SemanticVersionTests
    {
        [Theory]
        [InlineData("0.1.0", 0, 1, 0)]
        [InlineData("2.10.33", 2, 10, 33)]
        public void Parses_three_part_versions(string text, int major, int minor, int patch)
        {
            Assert.True(SemanticVersion.TryParse(text, out var version));
            Assert.Equal(new SemanticVersion(major, minor, patch), version);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("1.0")]
        [InlineData("1.0.0.0")]
        [InlineData("1.a.0")]
        [InlineData("-1.0.0")]
        [InlineData(" 1.0.0")]
        public void Rejects_malformed_versions(string text)
        {
            Assert.False(SemanticVersion.TryParse(text, out _));
        }

        [Fact]
        public void Same_major_with_different_minor_and_patch_is_compatible()
        {
            Assert.True(new SemanticVersion(1, 0, 0).IsCompatibleWith(new SemanticVersion(1, 4, 7)));
        }

        [Fact]
        public void Different_major_is_incompatible()
        {
            Assert.False(new SemanticVersion(1, 0, 0).IsCompatibleWith(new SemanticVersion(2, 0, 0)));
        }

        [Fact]
        public void Round_trips_through_text()
        {
            var version = new SemanticVersion(3, 2, 1);
            Assert.True(SemanticVersion.TryParse(version.ToString(), out var parsed));
            Assert.Equal(version, parsed);
        }

        [Fact]
        public void Network_version_is_the_major_number_only()
        {
            Assert.Equal(ModVersion.Current.Major.ToString(), ModVersion.NetworkVersion);
        }
    }
}
