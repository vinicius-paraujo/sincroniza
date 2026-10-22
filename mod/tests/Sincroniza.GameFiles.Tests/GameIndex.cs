using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;

namespace Sincroniza.GameFiles.Tests {
    /// <summary>
    /// The state machines of the installed game, per scene: object, then FSM, then state, then the events
    /// that leave that state.
    /// </summary>
    public sealed class GameIndex {
        private static readonly Lazy<GameIndex> Instance = new Lazy<GameIndex>(Load);

        [JsonProperty("scenes")]
        public Dictionary<string, Dictionary<string, Dictionary<string, Dictionary<string, List<string>>>>> Scenes { get; set; }

        [JsonProperty("targetReferences")]
        public Dictionary<string, Dictionary<string, Dictionary<string, List<string>>>> TargetReferences { get; set; }

        [JsonProperty("healthObjects")]
        public Dictionary<string, List<string>> HealthObjects { get; set; }

        public static string Path =>
            typeof(GameIndex).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "GameIndex")?.Value;

        public static bool Available => !string.IsNullOrEmpty(Path) && File.Exists(Path);

        public static GameIndex Current => Instance.Value;

        private static GameIndex Load() => JsonConvert.DeserializeObject<GameIndex>(File.ReadAllText(Path));

        /// <summary>Finds an FSM on an object in any of the given scenes.</summary>
        public Dictionary<string, List<string>> Fsm(IEnumerable<string> scenes, string obj, string fsm) {
            foreach (var scene in scenes) {
                if (Scenes.TryGetValue(scene, out var objects)
                    && objects.TryGetValue(obj, out var fsms)
                    && fsms.TryGetValue(fsm, out var states)) {
                    return states;
                }
            }

            return null;
        }

        public bool HasObject(IEnumerable<string> scenes, string obj) =>
            scenes.Any(scene => Scenes.TryGetValue(scene, out var objects) && objects.ContainsKey(obj));

        public bool HasTargetReference(IEnumerable<string> scenes, string obj, string fsm, string variable) =>
            TargetReferences != null && scenes.Any(scene => TargetReferences.TryGetValue(scene, out var objects)
                && objects.TryGetValue(obj, out var machines) && machines.TryGetValue(fsm, out var references)
                && references.Contains(variable));

        public bool HasHealth(IEnumerable<string> scenes, string obj) => HealthObjects != null
            && scenes.Any(scene => HealthObjects.TryGetValue(scene, out var objects) && objects.Contains(obj));
    }
}
