using System.Linq;
using System.Text.RegularExpressions;

namespace Sincroniza.Debug.Core.Survey;

/// <summary>
/// Tells whether an object is an enemy of one of the surveyed kinds by its name, as the room names its copies:
/// "Climber 1", "Moss Charger 1 (2)", and a replica with "(Clone)" after either.
/// </summary>
public sealed class EnemyKinds
{
    private readonly Regex[] _patterns;

    public EnemyKinds(string[] kinds)
    {
        _patterns = kinds.Select(kind => new Regex("^" + Regex.Escape(kind) + @"( \d+)?( \(\d+\))?(\(Clone\))?$")).ToArray();
    }

    public bool Matches(string name) => _patterns.Any(pattern => pattern.IsMatch(name));
}
