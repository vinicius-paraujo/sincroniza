using System;
using System.IO;
using System.Text;
using Sincroniza.Core.Skins;
using Xunit;
using static Sincroniza.Core.Tests.Skins.CatalogSamples;

namespace Sincroniza.Core.Tests.Skins;

public sealed class SkinFilesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sincroniza-files-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private static void Store(SkinCache cache, string content) =>
        cache.Store(Digest(content), new MemoryStream(Encoding.UTF8.GetBytes(content)));

    [Fact]
    public void A_skin_is_ready_only_with_all_three_images()
    {
        var cache = new SkinCache(_root);
        CatalogVariant variant = Variant(1, "a");
        Store(cache, "ak");
        Store(cache, "as");
        Assert.False(SkinFiles.Ready(variant, cache));
        Store(cache, "ap");
        Assert.True(SkinFiles.Ready(variant, cache));
    }

    [Fact]
    public void A_skin_without_its_own_sprint_is_ready_with_its_two_images()
    {
        var cache = new SkinCache(_root);
        CatalogVariant variant = Variant(1, "b");
        variant.Files.RemoveAll(file => file.Name == CatalogFile.Sprint);
        Store(cache, "bk");
        Assert.False(SkinFiles.Ready(variant, cache));
        Store(cache, "bp");
        Assert.True(SkinFiles.Ready(variant, cache));
    }

    [Fact]
    public void Only_the_missing_images_are_asked_for_and_counted()
    {
        var cache = new SkinCache(_root);
        var queue = new DownloadQueue();
        CatalogVariant variant = Variant(1, "a");
        Store(cache, "ak");
        Assert.True(SkinFiles.Request(variant, cache, queue, DownloadPriority.OwnSkin));
        Assert.Equal(2, queue.Waiting);
        Assert.False(queue.IsPending(Digest("ak")));
        Assert.Equal(4, SkinFiles.MissingBytes(variant, cache));
    }

    [Fact]
    public void Nothing_is_asked_for_a_skin_already_downloaded()
    {
        var cache = new SkinCache(_root);
        var queue = new DownloadQueue();
        foreach (string content in new[] { "ak", "as", "ap" }) Store(cache, content);
        Assert.False(SkinFiles.Request(Variant(1, "a"), cache, queue, DownloadPriority.OwnSkin));
        Assert.Equal(0, queue.Waiting);
    }
}
