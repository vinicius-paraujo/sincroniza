using System;
using System.Globalization;
using System.Linq;

namespace Sincroniza.Installer.Core.Updates;

/// <summary>
/// A release number such as 1.1.0b: major, minor and patch, with an optional stage label right after the patch.
/// The installer reads the mod only through metadata, so it keeps its own copy of this rule instead of referencing
/// the mod's assemblies.
/// </summary>
public sealed class ReleaseVersion : IComparable<ReleaseVersion>
{
    private ReleaseVersion(int major, int minor, int patch, string label)
    {
        Major = major;
        Minor = minor;
        Patch = patch;
        Label = label;
    }

    public int Major { get; }
    public int Minor { get; }
    public int Patch { get; }

    /// <summary>Lowercase letters marking a pre-release stage, or empty for a final release.</summary>
    public string Label { get; }

    public static bool TryParse(string text, out ReleaseVersion version)
    {
        version = null;
        string[] parts = text?.Split('.');
        if (parts == null || parts.Length != 3)
        {
            return false;
        }

        string last = parts[2];
        int digits = last.TakeWhile(char.IsDigit).Count();
        string label = last.Substring(digits);
        if (!label.All(c => c >= 'a' && c <= 'z')
            || !TryNumber(parts[0], out int major)
            || !TryNumber(parts[1], out int minor)
            || !TryNumber(last.Substring(0, digits), out int patch))
        {
            return false;
        }

        version = new ReleaseVersion(major, minor, patch, label);
        return true;
    }

    /// <summary>
    /// Numbers decide first. With the same numbers, a labelled stage comes before the final release, so 1.2.0b is
    /// older than 1.2.0.
    /// </summary>
    public int CompareTo(ReleaseVersion other)
    {
        if (other == null)
        {
            return 1;
        }

        int numbers = Major != other.Major ? Major.CompareTo(other.Major)
            : Minor != other.Minor ? Minor.CompareTo(other.Minor)
            : Patch.CompareTo(other.Patch);
        if (numbers != 0)
        {
            return numbers;
        }

        if (Label.Length == 0 || other.Label.Length == 0)
        {
            return other.Label.Length.CompareTo(Label.Length);
        }

        return string.CompareOrdinal(Label, other.Label);
    }

    public bool IsNewerThan(ReleaseVersion other) => CompareTo(other) > 0;

    public override string ToString() => $"{Major}.{Minor}.{Patch}{Label}";

    private static bool TryNumber(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
}
