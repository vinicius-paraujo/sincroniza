using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Sincroniza.Core.Bosses;

namespace Sincroniza.Core.Difficulty
{
    /// <summary>
    /// Chooses the difficulty profile of an entity from the fight files and the elite list: a boss of a known
    /// fight, any enemy in the room of an encounter that closes the arena, or an elite enemy anywhere. Every other
    /// enemy keeps the game's behaviour.
    /// </summary>
    public sealed class DifficultyCatalog
    {
        private static readonly Regex CopySuffix = new Regex(@"(\s*\(\d+\)|\(Clone\))+$", RegexOptions.Compiled);

        private readonly BossCatalog _fights;
        private readonly HashSet<string> _elite;

        public DifficultyCatalog(BossCatalog fights, IEnumerable<string> elite)
        {
            _fights = fights;
            _elite = new HashSet<string>(elite, StringComparer.Ordinal);
        }

        public DifficultyProfile For(string scene, string objectName)
        {
            var fights = _fights.InScene(scene).ToList();
            if (fights.Any(fight => fight.Bosses.Contains(objectName, StringComparer.Ordinal))) return DifficultyProfile.Boss;
            if (fights.Any(fight => fight.Bosses.Count == 0)) return DifficultyProfile.Encounter;
            return _elite.Contains(BaseName(objectName)) ? DifficultyProfile.Elite : null;
        }

        /// <summary>The name a room gives to every copy of an enemy: "Zombie Guard (1)" and clones are "Zombie Guard".</summary>
        public static string BaseName(string objectName) => CopySuffix.Replace(objectName, string.Empty);
    }
}
