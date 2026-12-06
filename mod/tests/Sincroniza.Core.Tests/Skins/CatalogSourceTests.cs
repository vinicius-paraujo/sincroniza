using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Sincroniza.Core.Skins;
using Sincroniza.Core.Visuals;
using Xunit;
using static Sincroniza.Core.Tests.Skins.CatalogSamples;

namespace Sincroniza.Core.Tests.Skins;

public sealed class CatalogSourceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sincroniza-source-" + Guid.NewGuid().ToString("N"));
    private readonly Site _site = new Site();
    private readonly SkinCache _cache;
    private readonly CatalogSource _source;

    public CatalogSourceTests()
    {
        _cache = new SkinCache(_root);
        _source = new CatalogSource(_site, _cache, Parse);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private sealed class Site : ICatalogTransport
    {
        public CatalogResponse Next { get; set; } = CatalogResponse.Unreachable;
        public List<string> Tags { get; } = new List<string>();

        public CatalogResponse Fetch(string etag)
        {
            Tags.Add(etag);
            return Next;
        }
    }

    private void Downloaded(params string[] contents)
    {
        foreach (string content in contents) _cache.Store(Digest(content), new MemoryStream(Encoding.UTF8.GetBytes(content)));
    }

    [Fact]
    public void A_new_catalog_is_saved_and_used()
    {
        _site.Next = CatalogResponse.Changed(Json(Catalog(Skin(1, Variant(1, "a")))), "\"r1\"");
        CatalogState state = _source.Refresh();
        Assert.True(state.Online);
        Assert.True(state.Catalog.Lists(new SkinChoice(1, 1)));
        Assert.Equal("\"r1\"", _cache.LoadTag());
        Assert.Null(_site.Tags[0]);
    }

    [Fact]
    public void The_saved_tag_is_sent_and_an_unchanged_answer_keeps_the_saved_catalog()
    {
        _site.Next = CatalogResponse.Changed(Json(Catalog(Skin(1, Variant(1, "a")))), "\"r1\"");
        _source.Refresh();
        _site.Next = CatalogResponse.Unchanged;
        CatalogState state = _source.Refresh();
        Assert.Equal("\"r1\"", _site.Tags[1]);
        Assert.True(state.Online);
        Assert.True(state.Catalog.Lists(new SkinChoice(1, 1)));
    }

    [Fact]
    public void Files_of_a_withdrawn_skin_leave_the_cache_when_the_site_answers()
    {
        Downloaded("ak", "as", "ap", "bk");
        _site.Next = CatalogResponse.Changed(Json(Catalog(Skin(1, Variant(1, "a")))), "\"r2\"");
        _source.Refresh();
        Assert.True(_cache.Has(Digest("ak")));
        Assert.False(_cache.Has(Digest("bk")));
    }

    [Fact]
    public void Without_an_answer_the_saved_catalog_is_used_offline_and_nothing_is_deleted()
    {
        _site.Next = CatalogResponse.Changed(Json(Catalog(Skin(1, Variant(1, "a")))), "\"r1\"");
        _source.Refresh();
        Downloaded("orphan");
        _site.Next = CatalogResponse.Unreachable;
        CatalogState state = _source.Refresh();
        Assert.False(state.Online);
        Assert.True(state.Catalog.Lists(new SkinChoice(1, 1)));
        Assert.True(_cache.Has(Digest("orphan")));
    }

    [Fact]
    public void Without_an_answer_or_a_saved_catalog_only_the_game_knight_is_left()
    {
        CatalogState state = _source.Refresh();
        Assert.False(state.Online);
        Assert.Empty(state.Catalog.Skins);
    }

    [Fact]
    public void An_unreadable_answer_counts_as_no_answer_and_keeps_the_saved_catalog()
    {
        _site.Next = CatalogResponse.Changed(Json(Catalog(Skin(1, Variant(1, "a")))), "\"r1\"");
        _source.Refresh();
        Downloaded("ak");
        _site.Next = CatalogResponse.Changed("<html>maintenance</html>", "\"x\"");
        CatalogState state = _source.Refresh();
        Assert.False(state.Online);
        Assert.True(state.Catalog.Lists(new SkinChoice(1, 1)));
        Assert.Equal("\"r1\"", _cache.LoadTag());
        Assert.True(_cache.Has(Digest("ak")));
    }

    [Fact]
    public void The_saved_catalog_is_offered_offline_before_the_site_is_asked()
    {
        Assert.Empty(_source.Saved().Catalog.Skins);
        _site.Next = CatalogResponse.Changed(Json(Catalog(Skin(1, Variant(1, "a")))), "\"r1\"");
        _source.Refresh();
        CatalogState saved = new CatalogSource(_site, _cache, Parse).Saved();
        Assert.False(saved.Online);
        Assert.True(saved.Catalog.Lists(new SkinChoice(1, 1)));
        Assert.Single(_site.Tags);
    }

    [Fact]
    public void An_unreadable_saved_catalog_is_asked_for_again_in_full()
    {
        _cache.SaveCatalog("not json", "\"stale\"");
        _source.Refresh();
        Assert.Null(_site.Tags[0]);
    }
}
