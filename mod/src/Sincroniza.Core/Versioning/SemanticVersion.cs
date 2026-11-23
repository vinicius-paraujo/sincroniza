using System;
using System.Globalization;

namespace Sincroniza.Core.Versioning;

/// <summary>
/// A major.minor.patch version, with an optional stage label written right after the patch, as in 1.0.0b for a
/// beta. Players can only share a session when the major numbers match.
/// </summary>
public sealed class SemanticVersion : IEquatable<SemanticVersion>
{
    public int Major { get; }
    public int Minor { get; }
    public int Patch { get; }

    /// <summary>The stage label, made of lowercase letters, or empty for a final release.</summary>
    public string Label { get; }

    public SemanticVersion(int major, int minor, int patch, string label = "")
    {
        if (major < 0 || minor < 0 || patch < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(major), "Version numbers cannot be negative.");
        }

        label ??= "";
        if (!IsLabel(label))
        {
            throw new ArgumentException("A version label is made of lowercase letters only.", nameof(label));
        }

        Major = major;
        Minor = minor;
        Patch = patch;
        Label = label;
    }

    public static bool TryParse(string text, out SemanticVersion version)
    {
        version = null;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        string[] parts = text.Split('.');
        if (parts.Length != 3)
        {
            return false;
        }

        // The label follows the patch number directly, so the last part splits where its digits end.
        int digits = 0;
        while (digits < parts[2].Length && char.IsDigit(parts[2][digits]))
        {
            digits++;
        }

        string label = parts[2].Substring(digits);
        parts[2] = parts[2].Substring(0, digits);
        if (!IsLabel(label))
        {
            return false;
        }

        int[] numbers = new int[3];
        for (int i = 0; i < 3; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
            {
                return false;
            }
        }

        version = new SemanticVersion(numbers[0], numbers[1], numbers[2], label);
        return true;
    }

    // Minor and patch releases keep the protocol compatible, so only the major number decides; the label marks the
    // stage of a release and does not change the protocol either.
    public bool IsCompatibleWith(SemanticVersion other) => other != null && other.Major == Major;

    public bool Equals(SemanticVersion other) =>
        other != null && other.Major == Major && other.Minor == Minor && other.Patch == Patch
        && string.Equals(other.Label, Label, StringComparison.Ordinal);

    public override bool Equals(object obj) => Equals(obj as SemanticVersion);

    public override int GetHashCode() =>
        ((Major * 397 ^ Minor) * 397 ^ Patch) * 397 ^ StringComparer.Ordinal.GetHashCode(Label);

    public override string ToString() =>
        string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}{3}", Major, Minor, Patch, Label);

    private static bool IsLabel(string label)
    {
        foreach (char character in label)
        {
            if (character < 'a' || character > 'z')
            {
                return false;
            }
        }

        return true;
    }
}
