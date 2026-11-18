using System;
using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Bosses;

namespace Sincroniza.GameFiles.Tests
{
    /// <summary>
    /// The family key of a fight: how it starts, who wakes it, how it ends, what exists besides the boss and
    /// whether the room shuts. Only fights with the same key may share the approval of one end-to-end case,
    /// so the key must change whenever a fight file or the game changes any of these five things.
    /// </summary>
    public static class FightSignature
    {
        public static string Key(BossFight fight, GameIndex index)
        {
            var end = End(fight, index);
            return string.Join(" | ", new[] {
                string.Join("+", Starts(fight)),
                Producers(fight),
                end.Kind,
                Extras(fight, index, end),
                ClosesRoom(fight, index) ? "fechada" : "aberta",
            });
        }

        private static IEnumerable<string> Starts(BossFight fight) =>
            fight.Starts.Select(start =>
            {
                if (start.Fsm == "Conversation Control") return "ferrao-dos-sonhos";
                if (start.Fsm == "Challenge Start") return "desafio";
                if (start.Object.Contains("Encounter")) return "encontro-separado";
                if (fight.Bosses.Contains(start.Object)) return fight.RequiresHit ? "golpe" : "sensor-do-corpo";
                return "area-da-arena";
            }).Distinct().OrderBy(kind => kind, StringComparer.Ordinal);

        private static string Producers(BossFight fight)
        {
            var bodies = fight.Starts.Any(start => fight.Bosses.Contains(start.Object));
            var arena = fight.Starts.Any(start => !fight.Bosses.Contains(start.Object));
            if (bodies && arena) return "corpo-e-arena";
            return bodies ? "corpo" : "arena";
        }

        private sealed class EndShape
        {
            public string Kind;
            public int Enemies;
        }

        // A state end is told apart by what the controller counts: waves, a fixed number of enemies, or nothing.
        private static EndShape End(BossFight fight, GameIndex index)
        {
            if (fight.End == null || fight.End.Kind != FightEndKind.FsmState) return new EndShape { Kind = "bosses-derrotados" };
            foreach (var scene in fight.Scenes)
            {
                var facts = Facts(index, scene, fight.End.Object, fight.End.Fsm);
                if (facts == null) continue;
                var states = index.Fsm(new[] { scene }, fight.End.Object, fight.End.Fsm) ?? new Dictionary<string, List<string>>();
                if (states.Keys.Any(state => state.StartsWith("wave", StringComparison.OrdinalIgnoreCase))) return new EndShape { Kind = "ondas" };
                if (facts.BattleEnemies > 0) return new EndShape { Kind = "contagem", Enemies = facts.BattleEnemies.Value };
                return new EndShape { Kind = "estado" };
            }

            return new EndShape { Kind = "estado-nao-encontrado" };
        }

        private static string Extras(BossFight fight, GameIndex index, EndShape end)
        {
            var extras = new SortedSet<string>(StringComparer.Ordinal);
            if (fight.Scenes.Any(scene => fight.Bosses.Any(boss => Machines(index, scene, boss).Any(fsm => fsm.Spawns.Count > 0))))
                extras.Add("cria-objetos");
            if (end.Kind == "contagem" && end.Enemies > Math.Max(fight.Bosses.Count, 1)) extras.Add("inimigos-adicionais");
            if (fight.Bosses.Count > 1) extras.Add("varios-corpos");
            return extras.Count == 0 ? "sem-extras" : string.Join("+", extras);
        }

        private static bool ClosesRoom(BossFight fight, GameIndex index) =>
            fight.Scenes.Any(scene => index.SignatureFacts.TryGetValue(scene, out var facts) && facts.ClosesRoom);

        private static FsmFacts Facts(GameIndex index, string scene, string obj, string fsm) =>
            index.SignatureFacts.TryGetValue(scene, out var facts)
            && facts.Fsms.TryGetValue(obj, out var machines)
            && machines.TryGetValue(fsm, out var result) ? result : null;

        private static IEnumerable<FsmFacts> Machines(GameIndex index, string scene, string obj) =>
            index.SignatureFacts.TryGetValue(scene, out var facts) && facts.Fsms.TryGetValue(obj, out var machines)
                ? machines.Values
                : Enumerable.Empty<FsmFacts>();
    }
}
