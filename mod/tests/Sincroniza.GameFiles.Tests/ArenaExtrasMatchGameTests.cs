using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Sincroniza.Core.Bosses;
using Xunit;

namespace Sincroniza.GameFiles.Tests
{
    /// <summary>
    /// Enemies and prizes a fight names by hand must exist in its rooms: a renamed or missing object would leave
    /// the enemy open to hits during the wait, or the prize free to take before the fight ends.
    /// </summary>
    public class ArenaExtrasMatchGameTests
    {
        private static readonly string Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses");

        private static BossFight[] Fights() => Directory.GetFiles(Folder, "*.json")
            .Select(path => JsonConvert.DeserializeObject<BossFight>(File.ReadAllText(path))).ToArray();

        [GameIndexFact]
        public void Every_arena_enemy_named_by_hand_has_health_in_its_rooms()
        {
            var missing = Fights().SelectMany(fight => fight.ArenaEnemies
                .Where(name => !GameIndex.Current.HasHealth(fight.Scenes, name)).Select(name => $"{fight.Id}: {name}")).ToArray();
            Assert.Empty(missing);
        }

        [GameIndexFact]
        public void Every_locked_object_has_the_event_it_ignores_in_its_rooms()
        {
            var missing = Fights().SelectMany(fight => fight.Locks
                .Where(entry => !Scenes(fight).Any(scene => scene.TryGetValue(entry.Object, out var fsms)
                    && fsms.Values.Any(states => states.Values.Any(events => events.Contains(entry.Event)))))
                .Select(entry => $"{fight.Id}: {entry.Object} / {entry.Event}")).ToArray();
            Assert.Empty(missing);
        }

        private static System.Collections.Generic.IEnumerable<System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>>>>> Scenes(BossFight fight) =>
            GameIndex.Current.Scenes.Where(scene => fight.Scenes.Contains(scene.Key)).Select(scene => scene.Value);
    }
}
