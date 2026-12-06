namespace Sincroniza.Core.Skins;

/// <summary>How one file download ended.</summary>
public enum DownloadOutcome
{
    /// <summary>The file is in the cache with the right digest.</summary>
    Stored,

    /// <summary>The site sent content with another digest; nothing was kept.</summary>
    Mismatch,

    /// <summary>The site was not reached or answered with an error.</summary>
    Failed,
}
