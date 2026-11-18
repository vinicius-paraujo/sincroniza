using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;

namespace Sincroniza.GameFiles.Tests
{
    /// <summary>
    /// The state machines of the installed game, per scene: object, then FSM, then state, then the events
    /// that leave that state.
    /// </summary>
    public sealed class GameIndex
    {
        private static readonly Lazy<GameIndex> Instance = new Lazy<GameIndex>(Load);

        [JsonProperty("scenes")]
        public Dictionary<string, Dictionary<string, Dictionary<string, Dictionary<string, List<string>>>>> Scenes { get; set; }

        [JsonProperty("targetReferences")]
        public Dictionary<string, Dictionary<string, Dictionary<string, List<string>>>> TargetReferences { get; set; }

        [JsonProperty("healthObjects")]
        public Dictionary<string, List<string>> HealthObjects { get; set; }

        /// <summary>Facts read from FSM actions, per scene, that the event names alone cannot show.</summary>
        [JsonProperty("signatureFacts")]
        public Dictionary<string, SceneFacts> SignatureFacts { get; set; }

        /// <summary>
        /// The active actions of each state, per scene, object and FSM, with their literal boolean parameters, such
        /// as "SetInvincible Invincible=false", for facts the events alone cannot show.
        /// </summary>
        [JsonProperty("stateActions")]
        public Dictionary<string, Dictionary<string, Dictionary<string, Dictionary<string, List<string>>>>> StateActions { get; set; }

        /// <summary>The actions of a state of an FSM in any of the given scenes, or null when the index lacks them.</summary>
        public List<string> Actions(IEnumerable<string> scenes, string obj, string fsm, string state)
        {
            foreach (string scene in scenes)
            {
                if (StateActions != null && StateActions.TryGetValue(scene, out Dictionary<string, Dictionary<string, Dictionary<string, List<string>>>> objects) && objects.TryGetValue(obj, out Dictionary<string, Dictionary<string, List<string>>> fsms)
                    && fsms.TryGetValue(fsm, out Dictionary<string, List<string>> states) && states.TryGetValue(state, out List<string> actions))
                {
                    return actions;
                }
            }

            return null;
        }

        public static string Path =>
            typeof(GameIndex).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "GameIndex")?.Value;

        public static bool Available => !string.IsNullOrEmpty(Path) && File.Exists(Path);

        public static GameIndex Current => Instance.Value;

        private static GameIndex Load() => JsonConvert.DeserializeObject<GameIndex>(File.ReadAllText(Path));

        /// <summary>Finds an FSM on an object in any of the given scenes.</summary>
        public Dictionary<string, List<string>> Fsm(IEnumerable<string> scenes, string obj, string fsm)
        {
            foreach (string scene in scenes)
            {
                if (Scenes.TryGetValue(scene, out Dictionary<string, Dictionary<string, Dictionary<string, List<string>>>> objects)
                    && objects.TryGetValue(obj, out Dictionary<string, Dictionary<string, List<string>>> fsms)
                    && fsms.TryGetValue(fsm, out Dictionary<string, List<string>> states))
                {
                    return states;
                }
            }

            return null;
        }

        public bool HasObject(IEnumerable<string> scenes, string obj) =>
            scenes.Any(scene => Scenes.TryGetValue(scene, out Dictionary<string, Dictionary<string, Dictionary<string, List<string>>>> objects) && objects.ContainsKey(obj));

        public bool HasTargetReference(IEnumerable<string> scenes, string obj, string fsm, string variable) =>
            TargetReferences != null && scenes.Any(scene => TargetReferences.TryGetValue(scene, out Dictionary<string, Dictionary<string, List<string>>> objects)
                && objects.TryGetValue(obj, out Dictionary<string, List<string>> machines) && machines.TryGetValue(fsm, out List<string> references)
                && references.Contains(variable));

        public bool HasHealth(IEnumerable<string> scenes, string obj) => HealthObjects != null
            && scenes.Any(scene => HealthObjects.TryGetValue(scene, out List<string> objects) && objects.Contains(obj));
    }
}

namespace Sincroniza.GameFiles.Tests
{
    /// <summary>What a scene's FSM actions reveal about a fight: whether the room shuts and what each FSM does.</summary>
    public sealed class SceneFacts
    {
        /// <summary>True when the scene has a battle gate or an FSM that sends BG CLOSE.</summary>
        [JsonProperty("closesRoom")]
        public bool ClosesRoom { get; set; }

        [JsonProperty("fsms")]
        public Dictionary<string, Dictionary<string, FsmFacts>> Fsms { get; set; } = new Dictionary<string, Dictionary<string, FsmFacts>>();
    }

    public sealed class FsmFacts
    {
        /// <summary>The enemy count the arena sets when it starts, or null when it is not a fixed number.</summary>
        [JsonProperty("battleEnemies")]
        public int? BattleEnemies { get; set; }

        /// <summary>Active actions that create objects, as "state:action".</summary>
        [JsonProperty("spawns")]
        public List<string> Spawns { get; set; } = new List<string>();
    }
}
