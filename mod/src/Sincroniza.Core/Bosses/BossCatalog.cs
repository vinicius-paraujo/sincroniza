using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Bosses
{
    /// <summary>
    /// The fights the mod knows, looked up by the scene the player is in.
    /// </summary>
    public sealed class BossCatalog
    {
        private readonly List<BossFight> _fights;

        public BossCatalog(IEnumerable<BossFight> fights)
        {
            _fights = fights.ToList();

            var duplicate = _fights.GroupBy(f => f.Id).FirstOrDefault(g => g.Count() > 1);
            if (duplicate != null)
            {
                throw new ArgumentException($"Two fights share the id '{duplicate.Key}'.");
            }
        }

        public IReadOnlyList<BossFight> All => _fights;

        /// <summary>The fights that take place in a scene, usually none or one.</summary>
        public IEnumerable<BossFight> InScene(string scene) =>
            _fights.Where(f => f.Scenes.Contains(scene, StringComparer.Ordinal));
    }
}
