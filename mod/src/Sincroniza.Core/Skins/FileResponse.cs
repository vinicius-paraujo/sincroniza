using System;
using System.IO;

namespace Sincroniza.Core.Skins;

/// <summary>What the site answered to a file request: its content, a request to wait, or a failure.</summary>
public sealed class FileResponse
{
    private FileResponse(Stream content, TimeSpan? retryAfter)
    {
        Content = content;
        RetryAfter = retryAfter;
    }

    /// <summary>The body to read, which the reader disposes; null unless the site sent the file.</summary>
    public Stream Content { get; }

    /// <summary>How long the site asked to wait before the next request; set only on a 429 answer.</summary>
    public TimeSpan? RetryAfter { get; }

    public static FileResponse Sent(Stream content) => new FileResponse(content, null);
    public static FileResponse TooMany(TimeSpan retryAfter) => new FileResponse(null, retryAfter);
    public static readonly FileResponse Failed = new FileResponse(null, null);
}
