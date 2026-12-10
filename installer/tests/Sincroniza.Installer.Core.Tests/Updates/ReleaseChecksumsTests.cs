using System;
using System.Collections.Generic;
using Sincroniza.Installer.Core.Updates;
using Xunit;

namespace Sincroniza.Installer.Core.Tests.Updates;

public class ReleaseChecksumsTests
{
    private static readonly string A = new string('a', 64);
    private static readonly string B = new string('B', 64);

    [Fact]
    public void Reads_paths_and_lowercase_hashes()
    {
        IReadOnlyDictionary<string, string> hashes = ReleaseChecksums.Parse($"{A}  Sincroniza/Sincroniza.exe\r\n{B}  Sincroniza.zip\n");

        Assert.Equal(A, hashes["Sincroniza/Sincroniza.exe"]);
        Assert.Equal(new string('b', 64), hashes["Sincroniza.zip"]);
        Assert.Equal(2, hashes.Count);
    }

    [Theory]
    [InlineData("abc  Sincroniza.zip")]
    [InlineData("zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz  Sincroniza.zip")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa Sincroniza.zip")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa  ")]
    public void Rejects_malformed_lines(string line)
    {
        Assert.Throws<FormatException>(() => ReleaseChecksums.Parse(line));
    }

    [Fact]
    public void Rejects_a_repeated_path()
    {
        Assert.Throws<FormatException>(() => ReleaseChecksums.Parse($"{A}  Sincroniza.zip\n{A}  Sincroniza.zip"));
    }
}
