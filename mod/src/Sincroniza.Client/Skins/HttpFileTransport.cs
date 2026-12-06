using System;
using System.Globalization;
using System.Net;
using Sincroniza.Core.Skins;

namespace Sincroniza.Client.Skins;

/// <summary>Downloads one skin image from the site with HttpWebRequest.</summary>
internal sealed class HttpFileTransport : IFileTransport
{
    private const int TooManyRequests = 429;

    public FileResponse Open(string sha256)
    {
        var request = (HttpWebRequest)WebRequest.Create(SkinSite.File(sha256));
        request.Timeout = SkinSite.TimeoutMilliseconds;
        request.ReadWriteTimeout = SkinSite.TimeoutMilliseconds;
        request.UserAgent = SkinSite.UserAgent;
        try
        {
            var response = (HttpWebResponse)request.GetResponse();
            return FileResponse.Sent(new ResponseStream(response));
        }
        catch (WebException error) when (error.Response is HttpWebResponse answer && (int)answer.StatusCode == TooManyRequests)
        {
            using (answer)
                return FileResponse.TooMany(RetryAfter(answer.Headers["Retry-After"]));
        }
        catch (WebException error)
        {
            error.Response?.Close();
            return FileResponse.Failed;
        }
    }

    /// <summary>The site sends the wait in seconds; anything else falls back to the queue's default.</summary>
    private static TimeSpan RetryAfter(string header) =>
        int.TryParse(header, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) && seconds > 0
            ? TimeSpan.FromSeconds(Math.Min(seconds, 600))
            : TimeSpan.Zero;
}
