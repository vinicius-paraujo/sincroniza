using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Visuals;
using Xunit;

namespace Sincroniza.Core.Tests.Visuals;

public class SkinFamiliesTests
{
    private static KeyValuePair<byte, SkinManifest> Skin(byte id, string family) =>
        new KeyValuePair<byte, SkinManifest>(id, new SkinManifest { Id = id, Family = family });

    [Fact]
    public void A_family_becomes_one_entry_and_other_skins_stay_alone()
    {
        IReadOnlyList<IReadOnlyList<byte>> entries = SkinFamilies.Group(new[] { Skin(3, "among-us"), Skin(4, "among-us"), Skin(13, null), Skin(14, null), Skin(15, "among-us") });
        Assert.Equal(new[] { new byte[] { 3, 4, 15 }, new byte[] { 13 }, new byte[] { 14 } }, entries.Select(entry => entry.ToArray()));
    }

    [Fact]
    public void Stepping_wraps_around_the_family()
    {
        byte[] entry = new byte[] { 3, 4, 5 };
        Assert.Equal(4, SkinFamilies.Step(entry, 3, 1));
        Assert.Equal(5, SkinFamilies.Step(entry, 3, -1));
        Assert.Equal(3, SkinFamilies.Step(entry, 5, 1));
    }
}
