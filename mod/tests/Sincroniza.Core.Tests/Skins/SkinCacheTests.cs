using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Sincroniza.Core.Skins;
using Xunit;
using static Sincroniza.Core.Tests.Skins.CatalogSamples;

namespace Sincroniza.Core.Tests.Skins;

public sealed class SkinCacheTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sincroniza-cache-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private static Stream Content(string text) => new MemoryStream(Encoding.UTF8.GetBytes(text));

    [Fact]
    public void A_download_with_the_right_digest_is_kept()
    {
        var cache = new SkinCache(_root);
        string digest = Digest("knight");
        Assert.True(cache.Store(digest, Content("knight")));
        Assert.True(cache.Has(digest));
        Assert.Equal("knight", System.IO.File.ReadAllText(cache.PathOf(digest)));
    }

    [Fact]
    public void A_download_with_another_digest_leaves_nothing_behind()
    {
        var cache = new SkinCache(_root);
        string digest = Digest("knight");
        Assert.False(cache.Store(digest, Content("tampered")));
        Assert.False(cache.Has(digest));
        Assert.Empty(Directory.GetFiles(Path.Combine(_root, "files")));
    }

    [Fact]
    public void Pruning_deletes_what_the_catalog_no_longer_lists_and_half_written_downloads()
    {
        var cache = new SkinCache(_root);
        string kept = Digest("kept");
        string withdrawn = Digest("withdrawn");
        cache.Store(kept, Content("kept"));
        cache.Store(withdrawn, Content("withdrawn"));
        System.IO.File.WriteAllText(cache.PathOf(Digest("partial")) + ".part", "half");

        Assert.Equal(2, cache.Prune(new HashSet<string> { kept }));
        Assert.True(cache.Has(kept));
        Assert.False(cache.Has(withdrawn));
        Assert.Single(Directory.GetFiles(Path.Combine(_root, "files")));
    }

    [Fact]
    public void The_saved_catalog_comes_back_with_its_tag()
    {
        var cache = new SkinCache(_root);
        Assert.Null(cache.LoadCatalog());
        Assert.Null(cache.LoadTag());
        cache.SaveCatalog("{\"revision\":3}", "\"r3\"");
        Assert.Equal("{\"revision\":3}", cache.LoadCatalog());
        Assert.Equal("\"r3\"", cache.LoadTag());
        cache.SaveCatalog("{\"revision\":4}", null);
        Assert.Null(cache.LoadTag());
    }

    [Fact]
    public void A_listed_download_still_being_written_survives_pruning()
    {
        var cache = new SkinCache(_root);
        string listed = Digest("listed");
        Directory.CreateDirectory(Path.Combine(_root, "files"));
        System.IO.File.WriteAllText(cache.PathOf(listed) + ".part", "half");
        Assert.Equal(0, cache.Prune(new HashSet<string> { listed }));
        Assert.True(System.IO.File.Exists(cache.PathOf(listed) + ".part"));
    }
}
