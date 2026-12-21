using System;
using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using Xunit;
using static Sincroniza.Core.Tests.Skins.CatalogSamples;

namespace Sincroniza.Core.Tests.Skins;

public class SkinMenuTests
{
    private static readonly SkinCatalog Catalog3 = Catalog(
        Skin(1, Variant(1, "a")),
        Skin(3, Variant(1, "b"), Variant(2, "c"), Variant(3, "d")),
        Skin(4, Variant(1, "e")),
        Skin(5, Variant(1, "f")),
        Skin(6, Variant(1, "g")));

    private static IReadOnlyList<SkinMenuEntry> Online => SkinMenu.Entries(Catalog3, true, _ => false);

    [Fact]
    public void The_game_knight_comes_first_and_each_entry_gets_one_row_with_its_variants()
    {
        IReadOnlyList<SkinMenuEntry> entries = Online;
        Assert.Equal(new ushort[] { 0, 1, 3, 4, 5, 6 }, entries.Select(entry => entry.Skin));
        Assert.Equal(new byte[] { 1, 2, 3 }, entries[2].Variants);
        Assert.True(entries[2].IsFamily);
        Assert.False(entries[1].IsFamily);
        Assert.Equal(SkinChoice.Default, entries[0].First);
    }

    [Fact]
    public void Entries_follow_their_names_in_the_language_and_not_their_numbers()
    {
        CatalogSkin Named(int id, string english, string portuguese = null)
        {
            CatalogSkin skin = Skin(id, Variant(1, "v" + id));
            skin.Name["en"] = english;
            if (portuguese != null) skin.Name["pt-BR"] = portuguese;
            return skin;
        }
        SkinCatalog catalog = Catalog(Named(1, "void"), Named(2, "Aspid"), Named(3, "Crimson"), Named(4, "Bird", "Pássaro"));
        Assert.Equal(new ushort[] { 0, 2, 4, 3, 1 }, SkinMenu.Entries(catalog, true, _ => false, "en").Select(entry => entry.Skin));
        Assert.Equal(new ushort[] { 0, 2, 3, 4, 1 }, SkinMenu.Entries(catalog, true, _ => false, "pt-BR").Select(entry => entry.Skin));
    }

    [Fact]
    public void Without_the_site_only_downloaded_variants_are_listed()
    {
        var downloaded = new HashSet<SkinChoice> { new SkinChoice(3, 2), new SkinChoice(6, 1) };
        IReadOnlyList<SkinMenuEntry> entries = SkinMenu.Entries(Catalog3, false, downloaded.Contains);
        Assert.Equal(new ushort[] { 0, 3, 6 }, entries.Select(entry => entry.Skin));
        Assert.Equal(new byte[] { 2 }, entries[1].Variants);
    }

    [Fact]
    public void The_arrows_wrap_around_a_family()
    {
        SkinMenuEntry family = Online[2];
        Assert.Equal(new SkinChoice(3, 2), family.Step(new SkinChoice(3, 1), 1));
        Assert.Equal(new SkinChoice(3, 1), family.Step(new SkinChoice(3, 3), 1));
        Assert.Equal(new SkinChoice(3, 3), family.Step(new SkinChoice(3, 1), -1));
    }

    [Fact]
    public void A_choice_is_found_in_its_row_only_with_a_listed_variant()
    {
        Assert.Equal(2, SkinMenu.RowOf(Online, new SkinChoice(3, 3)));
        Assert.Equal(-1, SkinMenu.RowOf(Online, new SkinChoice(3, 4)));
        Assert.Equal(0, SkinMenu.RowOf(Online, SkinChoice.Default));
    }

    [Fact]
    public void Previews_around_the_focus_are_the_other_variants_and_then_the_nearest_rows()
    {
        IReadOnlyList<SkinChoice> around = SkinMenu.Around(Online, new SkinChoice(3, 2));
        Assert.Equal(new[]
        {
            new SkinChoice(3, 1), new SkinChoice(3, 3),
            new SkinChoice(1, 1), new SkinChoice(4, 1),
            new SkinChoice(5, 1),
        }, around);
    }

    [Fact]
    public void The_game_knight_needs_no_preview_download()
    {
        Assert.DoesNotContain(SkinChoice.Default, SkinMenu.Around(Online, new SkinChoice(1, 1)));
    }

    [Fact]
    public void A_skin_is_withdrawn_only_when_the_site_answered_without_it()
    {
        var gone = new SkinChoice(9, 1);
        Assert.True(SkinMenu.Withdrawn(gone, new CatalogState(Catalog3, true)));
        Assert.False(SkinMenu.Withdrawn(gone, new CatalogState(Catalog3, false)));
        Assert.False(SkinMenu.Withdrawn(new SkinChoice(3, 3), new CatalogState(Catalog3, true)));
        Assert.False(SkinMenu.Withdrawn(SkinChoice.Default, new CatalogState(SkinCatalog.Empty, true)));
    }
}
