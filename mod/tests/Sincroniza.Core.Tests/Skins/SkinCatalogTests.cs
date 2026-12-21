using System.Collections.Generic;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using Xunit;
using static Sincroniza.Core.Tests.Skins.CatalogSamples;

namespace Sincroniza.Core.Tests.Skins;

public class SkinCatalogTests
{
    // The shape the site serves at /skins, trimmed to one entry.
    private const string SiteJson = @"{""revision"":58,""skins"":[{""id"":3,""kind"":""knight"",""name"":{""en"":""Among Us"",""pt-BR"":""Among Us""},
        ""author"":{""name"":""Ismoil""},""sourceUrl"":""https://discord.com/channels/1/2"",""origin"":""hkskins"",""variants"":[
        {""number"":1,""name"":{""en"":""Blue"",""pt-BR"":""Azul""},""files"":[
          {""name"":""Knight.png"",""bytes"":10,""width"":4096,""height"":4096,""sha256"":""" + A + @"""},
          {""name"":""Preview.png"",""bytes"":10,""width"":600,""height"":1092,""sha256"":""" + B + @"""},
          {""name"":""Sprint.png"",""bytes"":10,""width"":512,""height"":1024,""sha256"":""" + C + @"""}]}],
        ""publishedAt"":""2026-12-05T21:52:08.262Z""}]}";

    private const string A = "1111111111111111111111111111111111111111111111111111111111111111";
    private const string B = "2222222222222222222222222222222222222222222222222222222222222222";
    private const string C = "3333333333333333333333333333333333333333333333333333333333333333";

    [Fact]
    public void The_site_catalog_is_read_with_its_variants_and_files()
    {
        SkinCatalog catalog = Parse(SiteJson).Usable();
        Assert.Equal(58, catalog.Revision);
        CatalogVariant blue = catalog.Find(new SkinChoice(3, 1));
        Assert.NotNull(blue);
        Assert.Equal("Azul", CatalogText.In(blue.Name, "pt-BR"));
        Assert.Equal(A, blue.File(CatalogFile.Knight).Sha256);
        Assert.Equal(new HashSet<string> { A, B, C }, catalog.Digests());
    }

    [Fact]
    public void The_game_knight_is_always_listed_and_never_found()
    {
        SkinCatalog catalog = Catalog(Skin(1, Variant(1, "a")));
        Assert.True(catalog.Lists(SkinChoice.Default));
        Assert.Null(catalog.Find(SkinChoice.Default));
        Assert.False(catalog.Lists(new SkinChoice(1, 2)));
        Assert.False(catalog.Lists(new SkinChoice(2, 1)));
    }

    [Fact]
    public void Entries_the_mod_cannot_use_are_left_out()
    {
        CatalogSkin unknownKind = Skin(2, Variant(1, "b"));
        unknownKind.Kind = "enemy";
        CatalogSkin unsafeSource = Skin(3, Variant(1, "c"));
        unsafeSource.SourceUrl = "file:///C:/Windows/System32/calc.exe";
        CatalogVariant missingPreview = Variant(1, "d");
        missingPreview.Files.RemoveAt(2);
        CatalogVariant badDigest = Variant(1, "e");
        badDigest.Files[0].Sha256 = "../../evil";
        CatalogSkin unnamed = Skin(7, Variant(1, "f"));
        unnamed.Name = new Dictionary<string, string> { ["pt-BR"] = "Sem nome" };

        SkinCatalog usable = Catalog(Skin(1, Variant(1, "a")), unknownKind, unsafeSource, Skin(4, missingPreview),
            Skin(5, badDigest), Skin(6, Variant(13, "g")), unnamed).Usable();

        Assert.Equal(new[] { 1 }, usable.Skins.ConvertAll(skin => skin.Id));
    }

    [Fact]
    public void A_skin_without_its_own_sprint_is_listed_and_keeps_the_games_sprint()
    {
        CatalogVariant noSprint = Variant(1, "a");
        noSprint.Files.RemoveAll(file => file.Name == CatalogFile.Sprint);

        SkinCatalog usable = Catalog(Skin(1, noSprint), Skin(2, Variant(1, "b"))).Usable();

        Assert.Equal(new[] { 1, 2 }, usable.Skins.ConvertAll(skin => skin.Id));
        Assert.False(usable.Find(new SkinChoice(1, 1)).HasSprint);
        Assert.True(usable.Find(new SkinChoice(2, 1)).HasSprint);
    }

    [Fact]
    public void A_variant_with_a_second_sprint_or_an_unknown_image_is_left_out()
    {
        CatalogVariant twoSprints = Variant(1, "a");
        twoSprints.Files.Add(File(CatalogFile.Sprint, "a2"));
        CatalogVariant extra = Variant(1, "b");
        extra.Files.Add(File("Hud.png", "bh"));

        SkinCatalog usable = Catalog(Skin(1, twoSprints), Skin(2, extra), Skin(3, Variant(1, "c"))).Usable();

        Assert.Equal(new[] { 3 }, usable.Skins.ConvertAll(skin => skin.Id));
    }

    [Fact]
    public void A_number_listed_twice_is_dropped_rather_than_guessed()
    {
        SkinCatalog usable = Catalog(Skin(1, Variant(1, "a")), Skin(1, Variant(1, "b")), Skin(2, Variant(1, "c"))).Usable();
        Assert.Equal(new[] { 2 }, usable.Skins.ConvertAll(skin => skin.Id));
    }

    [Fact]
    public void Entries_are_ordered_by_number()
    {
        SkinCatalog usable = Catalog(Skin(9, Variant(1, "a")), Skin(2, Variant(1, "b"))).Usable();
        Assert.Equal(new[] { 2, 9 }, usable.Skins.ConvertAll(skin => skin.Id));
    }

    [Fact]
    public void A_hud_brings_its_frame_its_orb_or_both()
    {
        CatalogVariant orbOnly = HudVariant(1, "o", hud: false);
        CatalogVariant frameOnly = HudVariant(1, "f", orb: false);
        CatalogVariant nothing = HudVariant(1, "n", hud: false, orb: false);
        CatalogVariant withKnight = HudVariant(1, "k");
        withKnight.Files.Add(File(CatalogFile.Knight, "kk"));

        SkinCatalog usable = Catalog(HudSkin(1, HudVariant(1, "a")), HudSkin(2, orbOnly), HudSkin(3, frameOnly),
            HudSkin(4, nothing), HudSkin(5, withKnight)).Usable();

        Assert.Equal(new[] { 1, 2, 3 }, usable.Skins.ConvertAll(skin => skin.Id));
    }

    [Fact]
    public void Knights_and_huds_are_kept_apart_while_the_cache_keeps_both()
    {
        SkinCatalog all = Catalog(Skin(1, Variant(1, "a")), HudSkin(2, HudVariant(1, "b"))).Usable();
        var state = new CatalogState(all, true);

        Assert.Equal(new[] { 1 }, state.Catalog.Skins.ConvertAll(skin => skin.Id));
        Assert.Equal(new[] { 2 }, state.Huds.Skins.ConvertAll(skin => skin.Id));
        Assert.Null(state.Catalog.Find(new SkinChoice(2, 1)));
        Assert.Contains(state.Huds.Find(new SkinChoice(2, 1)).File(CatalogFile.Hud).Sha256, state.All.Digests());
    }
}
