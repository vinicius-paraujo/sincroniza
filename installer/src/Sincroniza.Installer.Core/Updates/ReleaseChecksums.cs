using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Installer.Core.Updates;

/// <summary>
/// Reads the SHA256SUMS.txt published with each release: one line per file, the hash, two spaces and the path,
/// as sha256sum writes it.
/// </summary>
public static class ReleaseChecksums
{
    private const int HashLength = 64;
    private const string Separator = "  ";

    /// <summary>Maps each path, with forward slashes, to its lowercase SHA-256.</summary>
    /// <exception cref="FormatException">A line is malformed or a path repeats.</exception>
    public static IReadOnlyDictionary<string, string> Parse(string text)
    {
        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string line in text.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0))
        {
            string hash = line.Length > HashLength ? line.Substring(0, HashLength).ToLowerInvariant() : null;
            bool separated = line.Length > HashLength + Separator.Length
                && line.Substring(HashLength, Separator.Length) == Separator;
            if (!IsSha256(hash) || !separated)
            {
                throw new FormatException($"Malformed checksum line: {line}");
            }

            string path = line.Substring(HashLength + Separator.Length).Replace('\\', '/');
            if (hashes.ContainsKey(path))
            {
                throw new FormatException($"Repeated checksum path: {path}");
            }

            hashes.Add(path, hash);
        }

        return hashes;
    }

    public static bool IsSha256(string text) =>
        text != null && text.Length == HashLength && text.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'));
}
