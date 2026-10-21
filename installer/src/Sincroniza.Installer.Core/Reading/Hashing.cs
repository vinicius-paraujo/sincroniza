using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace Sincroniza.Installer.Core.Reading
{
    public static class Hashing
    {
        public static string Sha256(Stream stream)
        {
            using (var sha = SHA256.Create())
            {
                return string.Concat(sha.ComputeHash(stream).Select(b => b.ToString("x2")));
            }
        }

        public static string Sha256(string path)
        {
            using (var stream = File.OpenRead(path))
            {
                return Sha256(stream);
            }
        }

        public static string Short(string hash) => hash.Substring(0, 8) + "…" + hash.Substring(hash.Length - 7);
    }
}
