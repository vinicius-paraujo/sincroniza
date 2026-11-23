using System.Collections.Generic;
using Sincroniza.Core.Visuals;
using Xunit;

namespace Sincroniza.Core.Tests.Visuals;

public class SkinManifestTests
{
    private static SkinManifest Valid() => new SkinManifest
    {
        Id = 3,
        Name = new Dictionary<string, string> { ["en"] = "Blue Among Us", ["pt-BR"] = "Among Us Azul" },
        Author = "Ismoil",
        Source = "https://discord.com/channels/283467363729408000/610754780461006848/1222360289471627274",
        Via = "HKSkins",
    };

    [Fact]
    public void A_complete_manifest_is_accepted()
    {
        Assert.Null(Valid().Problem());
        Assert.True(Valid().PublishedOnDiscord);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(256)]
    public void Ids_of_the_bundled_skins_or_beyond_the_protocol_are_refused(int id)
    {
        SkinManifest manifest = Valid();
        manifest.Id = id;
        Assert.NotNull(manifest.Problem());
    }

    [Theory]
    [InlineData("http://example.com/skin")]
    [InlineData("file:///C:/Windows/notepad.exe")]
    [InlineData("discord.com/channels/1")]
    [InlineData(null)]
    public void Only_an_https_source_can_be_opened(string source)
    {
        SkinManifest manifest = Valid();
        manifest.Source = source;
        Assert.NotNull(manifest.Problem());
    }

    [Fact]
    public void A_skin_without_author_or_english_name_is_refused()
    {
        SkinManifest noAuthor = Valid();
        noAuthor.Author = " ";
        Assert.NotNull(noAuthor.Problem());
        SkinManifest noEnglish = Valid();
        noEnglish.Name.Remove("en");
        Assert.NotNull(noEnglish.Problem());
    }

    [Fact]
    public void A_missing_translation_falls_back_to_english()
    {
        SkinManifest manifest = Valid();
        Assert.Equal("Among Us Azul", manifest.NameIn("pt-BR"));
        Assert.Equal("Blue Among Us", manifest.NameIn("es"));
        Assert.Equal("Blue Among Us", manifest.NameIn(null));
    }

    [Fact]
    public void Other_sites_are_not_described_as_discord()
    {
        SkinManifest manifest = Valid();
        manifest.Source = "https://drive.google.com/drive/folders/1";
        Assert.Null(manifest.Problem());
        Assert.False(manifest.PublishedOnDiscord);
    }

    [Fact]
    public void The_missing_skin_notice_appears_once_per_session()
    {
        var notice = new MissingSkinNotice();
        Assert.False(notice.ShouldShow(VisualCatalog.Default, false));
        Assert.False(notice.ShouldShow(5, true));
        Assert.True(notice.ShouldShow(5, false));
        Assert.False(notice.ShouldShow(7, false));
        notice.Reset();
        Assert.True(notice.ShouldShow(7, false));
    }

    [Fact]
    public void A_variant_needs_its_family_and_both_names()
    {
        SkinManifest manifest = Valid();
        manifest.Family = "among-us";
        manifest.FamilyName = new Dictionary<string, string> { ["en"] = "Among Us" };
        manifest.Variant = new Dictionary<string, string> { ["en"] = "Blue", ["pt-BR"] = "Azul" };
        Assert.Null(manifest.Problem());
        Assert.Equal("Among Us", manifest.FamilyNameIn("pt-BR"));
        Assert.Equal("Azul", manifest.VariantIn("pt-BR"));

        manifest.Variant = null;
        Assert.NotNull(manifest.Problem());
        manifest.Family = null;
        Assert.NotNull(manifest.Problem());
        manifest.FamilyName = null;
        Assert.Null(manifest.Problem());
        Assert.Equal("Blue Among Us", manifest.FamilyNameIn("en"));
    }

}

public class SkinResidencyTests
{
    [Fact]
    public void Only_the_most_recent_idle_skins_stay_loaded()
    {
        var residency = new SkinResidency(2);
        foreach (byte id in new byte[] { 3, 4, 5, 6 }) residency.Touch(id);
        Assert.Equal(new byte[] { 3, 4 }, residency.Evict(new byte[0]));
        Assert.True(residency.IsLoaded(5) && residency.IsLoaded(6));
    }

    [Fact]
    public void A_worn_skin_is_never_unloaded()
    {
        var residency = new SkinResidency(0);
        foreach (byte id in new byte[] { 3, 4, 5 }) residency.Touch(id);
        Assert.Equal(new byte[] { 4 }, residency.Evict(new byte[] { 3, 5 }));
        Assert.True(residency.IsLoaded(3) && residency.IsLoaded(5));
    }

    [Fact]
    public void Browsing_again_refreshes_a_skin()
    {
        var residency = new SkinResidency(1);
        residency.Touch(3);
        residency.Touch(4);
        residency.Touch(3);
        Assert.Equal(new byte[] { 4 }, residency.Evict(new byte[0]));
        Assert.True(residency.IsLoaded(3));
    }
}
