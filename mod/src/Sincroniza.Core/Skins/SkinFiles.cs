using System.Linq;

namespace Sincroniza.Core.Skins;

/// <summary>Whether the images of a variant are all in the cache, and asking for those that are not.</summary>
public static class SkinFiles
{
    /// <summary>A skin is applied only when all its images are in the cache, never half of it.</summary>
    public static bool Ready(CatalogVariant variant, SkinCache cache) => variant.Files.All(file => cache.Has(file.Sha256));

    /// <summary>Asks for the images still missing.</summary>
    /// <returns>Whether any was missing.</returns>
    public static bool Request(CatalogVariant variant, SkinCache cache, DownloadQueue queue, DownloadPriority priority)
    {
        bool missing = false;
        foreach (CatalogFile file in variant.Files.Where(file => !cache.Has(file.Sha256)))
        {
            queue.Want(file.Sha256, priority);
            missing = true;
        }
        return missing;
    }

    /// <summary>The bytes still to download, for the notice that offers the download.</summary>
    public static long MissingBytes(CatalogVariant variant, SkinCache cache) =>
        variant.Files.Where(file => !cache.Has(file.Sha256)).Sum(file => file.Bytes);
}
