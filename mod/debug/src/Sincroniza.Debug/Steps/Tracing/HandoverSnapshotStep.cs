using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using HutongGames.PlayMaker;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Writes one row per HKMP entity of the room: which body runs, its machines and their states, what they aim at,
    /// its hitboxes, and, with a probe, whether the running body loses health to a nail hit. Rows taken before and
    /// after a scene host change are compared to find what the handover leaves behind.
    /// </summary>
    public sealed class HandoverSnapshotStep : IStep
    {
        private readonly string _folder, _case, _phase;
        private readonly bool _probe;

        public HandoverSnapshotStep(string folder, string caseName, string phase, bool probe)
        {
            _folder = folder; _case = caseName; _phase = phase; _probe = probe;
        }

        public string Description => $"snapshot entities {_phase} ({_case})";
        public void Start() { }

        public StepResult Poll()
        {
            if (!Game.InGame) return StepResult.Waiting(Game.Describe());
            var manager = HkmpMenu.Find()?.ClientManager;
            if (manager == null) return StepResult.Failed("No HKMP client manager.");
            var entities = Entities(manager);
            var host = manager.IsSceneHost;
            var lines = new List<string>();
            if (entities.Count == 0)
            {
                // Without a session HKMP tracks nothing, so the room's own enemies and controller are written.
                foreach (var body in RoomBodies())
                {
                    lines.Add(string.Join("\t", DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture), _case, _phase,
                        "offline", "-", "-", "original", Name(body), Active(body), "-", "-", Position(body), Health(body),
                        Machines(body), Hitboxes(body), "-", "", ""));
                }
                Directory.CreateDirectory(_folder);
                File.AppendAllLines(Path.Combine(_folder, "handover.tsv"), lines);
                return StepResult.Succeeded($"{lines.Count} room bodies, offline");
            }
            foreach (DictionaryEntry entry in entities)
            {
                lines.Add(Row((ushort)entry.Key, entry.Value, host));
            }
            Directory.CreateDirectory(_folder);
            File.AppendAllLines(Path.Combine(_folder, "handover.tsv"), lines);
            var orphans = lines.Count(line => line.Contains("\tORPHAN"));
            return StepResult.Succeeded($"{lines.Count} entities, host {host}, orphans {orphans}");
        }

        /// <summary>Each HKMP entity of the room with the body that runs on this copy: the original unless HKMP drives a replica.</summary>
        internal static IEnumerable<KeyValuePair<string, GameObject>> RunningBodies()
        {
            var manager = HkmpMenu.Find()?.ClientManager;
            var entities = manager == null ? null : Entities(manager);
            if (entities == null || entities.Count == 0)
            {
                foreach (var body in RoomBodies()) yield return new KeyValuePair<string, GameObject>("room " + body.name, body);
                yield break;
            }
            foreach (DictionaryEntry entry in entities)
            {
                var type = entry.Value.GetType();
                var pair = type.GetProperty("Object").GetValue(entry.Value, null);
                var controlled = (bool)Field(type, "_isControlled").GetValue(entry.Value);
                var body = (GameObject)pair.GetType().GetProperty(controlled ? "Client" : "Host").GetValue(pair, null);
                yield return new KeyValuePair<string, GameObject>($"{entry.Key} {(controlled ? "replica" : "original")}", body);
            }
        }

        /// <summary>Every enemy and arena controller of the current room, for a copy without a session.</summary>
        private static IEnumerable<GameObject> RoomBodies() =>
            UnityEngine.Object.FindObjectsOfType<HealthManager>(true).Select(health => health.gameObject)
                .Concat(UnityEngine.Object.FindObjectsOfType<PlayMakerFSM>(true).Where(fsm => fsm.FsmName == "Battle Control" || fsm.FsmName == "summon" || fsm.FsmName == "Shot Mantis").Select(fsm => fsm.gameObject))
                // Projectiles come from a pool that lives outside the room.
                .Where(body => body.scene.name == Game.Scene || body.name.StartsWith("Shot Mantis"))
                .Distinct();

        private static IDictionary Entities(object manager)
        {
            var entityManager = Field(manager.GetType(), "_entityManager").GetValue(manager);
            return (IDictionary)Field(entityManager.GetType(), "_entities").GetValue(entityManager);
        }

        private string Row(ushort id, object entity, bool sceneHost)
        {
            var type = entity.GetType();
            var pair = type.GetProperty("Object").GetValue(entity, null);
            var original = (GameObject)pair.GetType().GetProperty("Host").GetValue(pair, null);
            var replica = (GameObject)pair.GetType().GetProperty("Client").GetValue(pair, null);
            var controlled = (bool)Field(type, "_isControlled").GetValue(entity);
            var running = controlled ? replica : original;
            if (replica != null && replica.GetComponent<ReplicaWatch>() == null)
            {
                var watch = replica.AddComponent<ReplicaWatch>();
                watch.Folder = _folder;
                watch.Id = id;
            }
            var replicaActive = replica != null && replica.activeInHierarchy;
            var originalActive = original != null && original.activeInHierarchy;
            // A replica shown while this copy runs the original has nothing driving it.
            var orphan = !controlled && replicaActive ? "ORPHAN" : "";
            var duplicate = originalActive && replicaActive ? "BOTH" : "";
            return string.Join("\t", new[] {
                DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture), _case, _phase, sceneHost ? "host" : "guest",
                id.ToString(CultureInfo.InvariantCulture), type.GetProperty("Type").GetValue(entity, null).ToString(),
                controlled ? "replica" : "original", Name(original), Active(original), Name(replica), Active(replica),
                Position(running), Health(running), Machines(running), Hitboxes(running),
                _probe && !controlled ? Probe(original) : "-", orphan, duplicate,
                // Held inside a summon that brings it in later: kept out of sight on every copy until let go.
                running != null && NailProbeStep.Carried(running) ? "CARRIED" : "",
                // What the replica hangs from: destroying that object takes the replica with it.
                replica == null ? "-" : replica.transform.parent == null ? "root" : replica.transform.parent.name,
            }.Select(value => (value ?? "").Replace('\t', ' ')));
        }

        // Unity names no caller for a destruction; the moment and the parent, beside this copy's mod log, tell what took it.
        private sealed class ReplicaWatch : MonoBehaviour
        {
            public string Folder;
            public ushort Id;

            private void OnDestroy()
            {
                try
                {
                    File.AppendAllText(Path.Combine(Folder, "replicas.txt"), string.Format(CultureInfo.InvariantCulture,
                        "{0:HH:mm:ss.fff} REPLICA DESTROYED {1} {2} parent {3} active {4}{5}", DateTime.Now, Id, name,
                        transform.parent == null ? "root" : transform.parent.name, gameObject.activeSelf, Environment.NewLine));
                }
                catch (Exception)
                {
                    // Tracing must never stop the destruction itself.
                }
            }
        }

        private static string Name(GameObject body) => body == null ? "null" : body.name;
        // "hidden" marks a body switched on but kept off by an inactive parent.
        private static string Active(GameObject body) =>
            body == null ? "-" : body.activeInHierarchy ? "on" : body.activeSelf ? "hidden" : "off";

        private static string Position(GameObject body)
        {
            if (body == null) return "-";
            var at = body.transform.position;
            return string.Format(CultureInfo.InvariantCulture, "{0:0.0},{1:0.0}", at.x, at.y);
        }

        private static string Health(GameObject body)
        {
            var health = body == null ? null : body.GetComponent<HealthManager>();
            if (health == null) return "-";
            return $"hp {health.hp}{(health.IsInvincible ? " invincible" : "")}{(health.GetIsDead() ? " dead" : "")}";
        }

        private static string Machines(GameObject body)
        {
            if (body == null) return "-";
            var hero = HeroController.instance == null ? null : HeroController.instance.gameObject;
            return string.Join("; ", body.GetComponents<PlayMakerFSM>().Select(fsm =>
            {
                var objects = fsm.FsmVariables.GameObjectVariables;
                var empty = objects.Count(variable => variable.Value == null);
                var aims = objects.Where(variable => variable.Name == "Hero" || variable.Name == "Knight" || variable.Name == "Target")
                    .Select(variable => variable.Name + "=" + (variable.Value == null ? "none" : variable.Value == hero ? "local" : variable.Value.name));
                // The aim Sincroniza installs, to measure which enemies chase the nearest player.
                var chosen = fsm.FsmVariables.FindFsmGameObject("Sincroniza Target");
                var aim = chosen == null ? "" : " aim=" + (chosen.Value == null ? "none" : chosen.Value == hero ? "local" : chosen.Value.name);
                // An arena controller's counters tell how far its waves got on each copy.
                var counters = fsm.FsmName != "Battle Control" ? "" : " " + string.Join(",",
                    fsm.FsmVariables.IntVariables.Select(variable => variable.Name + "=" + variable.Value)
                        .Concat(fsm.FsmVariables.BoolVariables.Select(variable => variable.Name + "=" + (variable.Value ? 1 : 0))));
                return $"{fsm.FsmName}:{fsm.ActiveStateName}{(fsm.enabled ? "" : " off")} empty {empty}/{objects.Length} {string.Join(",", aims)}{aim}{counters}";
            }));
        }

        private static string Hitboxes(GameObject body)
        {
            if (body == null) return "-";
            var damage = body.GetComponentsInChildren<DamageHero>(true);
            var live = damage.Count(item => item.enabled && item.gameObject.activeInHierarchy && item.damageDealt > 0);
            var colliders = body.GetComponentsInChildren<Collider2D>(true);
            var solid = colliders.Count(item => item.enabled && item.gameObject.activeInHierarchy);
            return $"damage {live}/{damage.Length} colliders {solid}/{colliders.Length}";
        }

        private static string Probe(GameObject original)
        {
            var health = original == null || !original.activeInHierarchy ? null : original.GetComponent<HealthManager>();
            if (health == null || health.GetIsDead()) return "-";
            var before = health.hp;
            health.Hit(new HitInstance
            {
                Source = HeroController.instance.gameObject,
                AttackType = AttackTypes.Nail,
                DamageDealt = 1,
                Multiplier = 1f,
                Direction = 0f,
                MagnitudeMultiplier = 1f,
            });
            return health.hp < before ? $"hit {before}->{health.hp}" : $"NO DAMAGE {before}";
        }

        private static FieldInfo Field(Type type, string name)
        {
            for (; type != null; type = type.BaseType)
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null) return field;
            }
            throw new MissingFieldException(name);
        }
    }
}
