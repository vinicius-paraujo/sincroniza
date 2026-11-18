using System;
using System.Globalization;

namespace Sincroniza.Core.Versioning
{
    /// <summary>
    /// A major.minor.patch version. Players can only share a session when the major numbers match.
    /// </summary>
    public sealed class SemanticVersion : IEquatable<SemanticVersion>
    {
        public int Major { get; }
        public int Minor { get; }
        public int Patch { get; }

        public SemanticVersion(int major, int minor, int patch)
        {
            if (major < 0 || minor < 0 || patch < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(major), "Version numbers cannot be negative.");
            }

            Major = major;
            Minor = minor;
            Patch = patch;
        }

        public static bool TryParse(string text, out SemanticVersion version)
        {
            version = null;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            var parts = text.Split('.');
            if (parts.Length != 3)
            {
                return false;
            }

            var numbers = new int[3];
            for (var i = 0; i < 3; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
                {
                    return false;
                }
            }

            version = new SemanticVersion(numbers[0], numbers[1], numbers[2]);
            return true;
        }

        // Minor and patch releases keep the protocol compatible, so only the major number decides.
        public bool IsCompatibleWith(SemanticVersion other) => other != null && other.Major == Major;

        public bool Equals(SemanticVersion other) =>
            other != null && other.Major == Major && other.Minor == Minor && other.Patch == Patch;

        public override bool Equals(object obj) => Equals(obj as SemanticVersion);

        public override int GetHashCode() => (Major * 397 ^ Minor) * 397 ^ Patch;

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}", Major, Minor, Patch);
    }
}
