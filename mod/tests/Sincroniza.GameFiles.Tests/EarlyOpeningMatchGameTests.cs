using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Sincroniza.Core.Bosses;
using Xunit;

namespace Sincroniza.GameFiles.Tests
{
    /// <summary>
    /// An arena whose start can also be left because its enemy died opens without a shared fight. That is the
    /// game's own behaviour and accepted for the Soul Sanctum Twister; any other fight gaining such a route must
    /// be looked at before it ships, so the list of fights with it is fixed here.
    /// </summary>
    public class EarlyOpeningMatchGameTests
    {
        private const string KilledEvent = "KILLED";
        private static readonly string[] Accepted = { "soul-sanctum-twister" };
        private static readonly string Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses");

        [GameIndexFact]
        public void Only_the_accepted_fights_open_when_their_enemy_dies_before_the_start()
        {
            var fights = Directory.GetFiles(Folder, "*.json")
                .Select(path => JsonConvert.DeserializeObject<BossFight>(File.ReadAllText(path))).ToArray();
            var found = fights
                .Where(fight => fight.Starts.Any(start =>
                {
                    var states = GameIndex.Current.Fsm(fight.Scenes, start.Object, start.Fsm);
                    return states != null && states.TryGetValue(start.FromState, out var events) && events.Contains(KilledEvent);
                }))
                .Select(fight => fight.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            Assert.Equal(Accepted, found);
            // Each of them must let that end through the hold, or the room stays shut once the enemy is gone.
            var declared = fights.Where(fight => fight.Starts.Any(start => start.EarlyEnd == KilledEvent))
                .Select(fight => fight.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            Assert.Equal(Accepted, declared);
        }
    }
}
