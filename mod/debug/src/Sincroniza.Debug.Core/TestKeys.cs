using System.Security.Cryptography;
using System.Text;

namespace Sincroniza.Debug.Core;

/// <summary>
/// The HKMP key a test player uses. It has the length and characters of a real key, and the same username always
/// gives the same key, so a player keeps its identity across attempts and reconnections.
/// </summary>
public static class TestKeys
{
    public const int Length = 56;

    private const string Characters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890";

    public static string For(string username)
    {
        var key = new StringBuilder(Length);
        using (var sha = SHA256.Create())
        {
            byte[] block = Encoding.UTF8.GetBytes("sincroniza-debug/" + username);
            while (key.Length < Length)
            {
                block = sha.ComputeHash(block);
                foreach (byte value in block)
                {
                    if (key.Length == Length) break;
                    key.Append(Characters[value % Characters.Length]);
                }
            }
        }

        return key.ToString();
    }
}
