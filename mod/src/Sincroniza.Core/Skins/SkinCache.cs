using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Sincroniza.Core.Skins;

/// <summary>
/// The skin images already downloaded, one file per digest under files/, and the last catalog the site sent.
/// A download is written to a temporary file and kept only when its digest is the one asked for, so a file in
/// the cache is always whole and always what the catalog named.
/// </summary>
public sealed class SkinCache
{
    private const string Extension = ".png";
    private const string Partial = ".part";
    private const string CatalogName = "catalog.json";
    private const string TagName = "catalog.etag";

    private readonly string _root;
    private readonly string _files;

    public SkinCache(string root)
    {
        _root = root;
        _files = Path.Combine(root, "files");
    }

    public string PathOf(string sha256) => Path.Combine(_files, sha256 + Extension);

    public bool Has(string sha256) => File.Exists(PathOf(sha256));

    /// <summary>Copies a download into the cache.</summary>
    /// <returns>Whether the content matched the digest; on a mismatch nothing is kept.</returns>
    public bool Store(string sha256, Stream content)
    {
        Directory.CreateDirectory(_files);
        string temporary = PathOf(sha256) + Partial;
        string actual;
        try
        {
            using (FileStream file = File.Create(temporary))
            using (var sha = SHA256.Create())
            using (var hashing = new CryptoStream(file, sha, CryptoStreamMode.Write))
            {
                content.CopyTo(hashing);
                hashing.FlushFinalBlock();
                actual = Hex(sha.Hash);
            }
        }
        catch
        {
            TryDelete(temporary);
            throw;
        }
        if (actual != sha256)
        {
            TryDelete(temporary);
            return false;
        }
        TryDelete(PathOf(sha256));
        File.Move(temporary, PathOf(sha256));
        return true;
    }

    /// <summary>
    /// Deletes every file the catalog no longer lists, finished or half written. A half-written file of a listed
    /// skin stays, since the download thread may be writing it right now.
    /// </summary>
    /// <returns>How many files were deleted.</returns>
    public int Prune(ISet<string> keep)
    {
        if (!Directory.Exists(_files)) return 0;
        int deleted = 0;
        foreach (string path in Directory.GetFiles(_files))
        {
            string name = Path.GetFileName(path);
            if (name.EndsWith(Partial, StringComparison.Ordinal)) name = name.Substring(0, name.Length - Partial.Length);
            bool kept = name.EndsWith(Extension, StringComparison.Ordinal)
                && keep.Contains(name.Substring(0, name.Length - Extension.Length));
            if (kept) continue;
            if (TryDelete(path)) deleted++;
        }
        return deleted;
    }

    public void SaveCatalog(string json, string etag)
    {
        Directory.CreateDirectory(_root);
        WriteReplacing(Path.Combine(_root, CatalogName), json);
        if (etag == null) TryDelete(Path.Combine(_root, TagName));
        else WriteReplacing(Path.Combine(_root, TagName), etag);
    }

    /// <returns>The saved catalog's text, or null when there is none.</returns>
    public string LoadCatalog() => ReadOrNull(Path.Combine(_root, CatalogName));

    /// <returns>The tag the site gave with the saved catalog, or null.</returns>
    public string LoadTag() => LoadCatalog() == null ? null : ReadOrNull(Path.Combine(_root, TagName));

    private static void WriteReplacing(string path, string text)
    {
        string temporary = path + Partial;
        File.WriteAllText(temporary, text, new UTF8Encoding(false));
        TryDelete(path);
        File.Move(temporary, path);
    }

    private static string ReadOrNull(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static bool TryDelete(string path)
    {
        try
        {
            if (!File.Exists(path)) return false;
            File.Delete(path);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string Hex(byte[] bytes) => string.Concat(bytes.Select(b => b.ToString("x2")).ToArray());
}
