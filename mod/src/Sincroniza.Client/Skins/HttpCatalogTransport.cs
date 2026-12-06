using System;
using System.IO;
using System.Net;
using System.Text;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Skins;

namespace Sincroniza.Client.Skins;

/// <summary>Reads the catalog over HTTPS with HttpWebRequest, which the game's runtime was checked to support.</summary>
internal sealed class HttpCatalogTransport : ICatalogTransport
{
    private readonly ILog _log;

    public HttpCatalogTransport(ILog log) => _log = log;

    public CatalogResponse Fetch(string etag)
    {
        try
        {
            var request = (HttpWebRequest)WebRequest.Create(SkinSite.Catalog);
            request.Timeout = SkinSite.TimeoutMilliseconds;
            request.ReadWriteTimeout = SkinSite.TimeoutMilliseconds;
            request.UserAgent = SkinSite.UserAgent;
            if (etag != null) request.Headers[HttpRequestHeader.IfNoneMatch] = etag;
            using (var response = (HttpWebResponse)request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                return CatalogResponse.Changed(reader.ReadToEnd(), response.Headers[HttpResponseHeader.ETag]);
        }
        catch (WebException error) when ((error.Response as HttpWebResponse)?.StatusCode == HttpStatusCode.NotModified)
        {
            error.Response.Close();
            return CatalogResponse.Unchanged;
        }
        catch (Exception error)
        {
            _log.Warn($"Skins catalog not reached: {error.GetType().Name}: {error.Message}");
            return CatalogResponse.Unreachable;
        }
    }
}
