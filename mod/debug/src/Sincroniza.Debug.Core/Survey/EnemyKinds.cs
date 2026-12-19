using System.Linq;
using System.Text.RegularExpressions;

namespace Sincroniza.Debug.Core.Survey;

/// <summary>
/// Tells whether an object is an enemy of one of the surveyed kinds by its name, as the room names its copies:
/// "Climber 1", "Moss Charger 1 (2)", and a replica with "(Clone)" after either.
/// </summary>
public sealed class EnemyKinds
{
    // The room numbers its copies of a kind, and a replica or a spawned enemy adds the clone suffix after either.
    private const string Numbering = @"( \d+)?( \(\d+\))?(\(Clone\))?$";
    private static readonly Regex NumberingAtEnd = new Regex(Numbering);

    private readonly Regex[] _patterns;

    public EnemyKinds(string[] kinds)
    {
        _patterns = kinds.Select(kind => new Regex("^" + Regex.Escape(kind) + Numbering)).ToArray();
    }

    /// <summary>The kind of an object: its name without the room's numbering or the clone suffix.</summary>
    public static string KindOf(string name) => NumberingAtEnd.Replace(name ?? "", "");

    public bool Matches(string name) => _patterns.Any(pattern => pattern.IsMatch(name));
}
