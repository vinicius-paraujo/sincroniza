using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Sincroniza.Client.Spectating;
using Sincroniza.Debug.Core;
using Sincroniza.Debug.Core.Handover;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Starts recording, in the background, every change of scene host this copy goes through and whether the bodies
    /// it runs keep making progress afterwards. The rules live in <see cref="LivenessMonitor"/>; this side only
    /// samples the game. Everything goes to <c>handover-watch.jsonl</c> beside the report.
    /// </summary>
    public sealed class HandoverWatchStep : IStep
    {
        private readonly string _folder;
        private readonly string[] _bosses;
        private readonly float _stopAfter;

        /// <param name="stopAfter">Seconds a boss may stay without progress after it is reported before the case stops
        /// as a failure; zero keeps the case running.</param>
        public HandoverWatchStep(string folder, string[] bosses, float stopAfter) { _folder = folder; _bosses = bosses; _stopAfter = stopAfter; }

        public string Description => $"watch changes of scene host ({string.Join(", ", _bosses)})";

        public void Start()
        {
            HandoverWatch.Stop();
            var watch = new GameObject("Sincroniza handover watch").AddComponent<HandoverWatch>();
            UnityEngine.Object.DontDestroyOnLoad(watch.gameObject);
            watch.Begin(_folder, _bosses, _stopAfter);
        }

        public StepResult Poll() => StepResult.Succeeded("writing " + Path.Combine(_folder, "handover-watch.jsonl"));
    }

    /// <summary>
    /// Stops the watch and reports what it found. By default findings are recorded, not judged, because the battery
    /// measures how often they happen; with <c>fail</c> a finding fails the case.
    /// </summary>
    public sealed class HandoverVerdictStep : IStep
    {
        private readonly bool _fail;

        public HandoverVerdictStep(bool fail) { _fail = fail; }

        public string Description => "summarise the changes of scene host";
        public void Start() { }

        public StepResult Poll()
        {
            var summary = HandoverWatch.Stop();
            if (summary == null) return StepResult.Failed("the handover watch was not running");
            return _fail && summary.Findings > 0 ? StepResult.Failed(summary.Text) : StepResult.Succeeded(summary.Text);
        }
    }

    internal sealed class WatchSummary
    {
        public int Findings;
        public string Text;
    }

    internal sealed class HandoverWatch : MonoBehaviour
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const float RoomMargin = 8f;
        private const float NoProgressSeconds = 10f;
        private static HandoverWatch _current;
        private float _stopAfter;

        /// <summary>Why the running case must stop now, or null. Read by the scenario runner every frame.</summary>
        public static string AbortReason { get; private set; }
        private const float PulseSeconds = 1f;
        private readonly LivenessMonitor _monitor = new LivenessMonitor();
        private readonly ProgressTracker _progress = new ProgressTracker();
        private readonly HashSet<string> _captured = new HashSet<string>();
        private readonly Dictionary<string, float> _lastPulse = new Dictionary<string, float>();
        private readonly List<Finding> _findings = new List<Finding>();
        private readonly Dictionary<string, string> _lastStates = new Dictionary<string, string>();
        private readonly HashSet<int> _roomHazards = new HashSet<int>();
        private readonly HashSet<string> _liveHazards = new HashSet<string>();
        private readonly HashSet<string> _errors = new HashSet<string>();
        private readonly HashSet<string> _deadBosses = new HashSet<string>();
        private string _file, _folder;
        private string[] _bosses;
        private bool? _host;
        private bool _fight;
        private string _scene;
        private int _takes, _losses;

        public void Begin(string folder, string[] bosses, float stopAfter)
        {
            _stopAfter = stopAfter;
            AbortReason = null;
            Directory.CreateDirectory(folder);
            _folder = folder;
            _file = Path.Combine(folder, "handover-watch.jsonl");
            _bosses = bosses;
            _current = this;
            Write("start", $"\"bosses\":{HandoverChaos.Json(string.Join(",", bosses))}");
        }

        public static WatchSummary Stop()
        {
            AbortReason = null;
            if (_current == null) return null;
            var watch = _current;
            var findings = watch._findings;
            var codes = string.Join(", ", findings.GroupBy(f => f.Code).Select(g => $"{g.Key} {g.Count()}"));
            // The worst each boss went through is declared even when no limit was crossed.
            var bosses = string.Join("; ", watch._progress.Summary());
            var text = $"took the room {watch._takes} times, lost it {watch._losses} times; findings: {(findings.Count == 0 ? "none" : codes)}; {bosses}";
            watch.Write("stop", $"\"takes\":{watch._takes},\"losses\":{watch._losses},\"findings\":{findings.Count},\"bosses\":{HandoverChaos.Json(bosses)}");
            Destroy(watch.gameObject);
            _current = null;
            return new WatchSummary { Findings = findings.Count, Text = text };
        }

        private void Update()
        {
            try
            {
                // A dead or busy knight does not stop the room: the host's death is exactly when the room changes
                // hands, so only a scene transition, when no room exists, pauses the watch.
                var gm = GameManager.instance;
                if (gm == null || gm.IsInSceneTransition || HeroController.instance == null) return;
                var menu = HkmpMenu.Find();
                if (!menu.Connected) return;
                var now = Time.unscaledTime;
                if (_scene != Game.Scene) RoomChanged();
                var entities = Entities(menu.ClientManager);
                if (entities == null) return;
                Role(menu.ClientManager.IsSceneHost, now, entities);
                Fight(now);
                foreach (DictionaryEntry entry in entities) Body((ushort)entry.Key, entry.Value, now);
                Hazards(entities, now);
                Report(_monitor.Tick(now));
            }
            catch (Exception e)
            {
                // A failing sample repeats every frame; each distinct error is written once.
                var message = e.GetType().Name + ": " + e.Message;
                if (_errors.Add(message)) Write("error", $"\"message\":{HandoverChaos.Json(message + " " + e.StackTrace)}");
            }
        }

        private void RoomChanged()
        {
            _scene = Game.Scene;
            _host = null;
            _lastStates.Clear();
            _roomHazards.Clear();
            _liveHazards.Clear();
            _deadBosses.Clear();
            _lastPulse.Clear();
            _monitor.LostRole();
            // Whatever already hurts in a new room, such as thorns, belongs to the room.
            foreach (var hazard in FindObjectsOfType<DamageHero>()) _roomHazards.Add(hazard.GetInstanceID());
            Write("room", $"\"scene\":{HandoverChaos.Json(_scene)}");
        }

        private void Role(bool host, float now, IDictionary entities)
        {
            if (_host == host) return;
            var first = _host == null;
            _host = host;
            if (!host)
            {
                if (!first) _losses++;
                _monitor.LostRole();
                Write("lost", "\"first\":" + (first ? "true" : "false"));
                return;
            }

            if (first)
            {
                _monitor.RunsFromStart();
                Write("hosts", "\"first\":true");
                return;
            }

            _takes++;
            _monitor.TookRole(now);
            // What each body looks like the moment this copy takes it over, before its first frame as a host.
            foreach (DictionaryEntry entry in entities)
            {
                var body = Running(entry.Value, out var original);
                if (!original || body == null) continue;
                Write("took", $"\"n\":{_takes},\"entity\":{HandoverChaos.Json(Key((ushort)entry.Key, entry.Value))},{Describe(body)}");
            }
        }

        private void Fight(float now)
        {
            var active = FindObjectOfType<SpectatorClient>()?.Fight?.Active == true;
            if (active == _fight) return;
            _fight = active;
            _monitor.FightActive(active, now);
            _progress.FightActive(active, now);
            Write("fight", "\"active\":" + (active ? "true" : "false"));
        }

        private void Body(ushort id, object entity, float now)
        {
            var body = Running(entity, out var original);
            if (body == null) return;
            var key = Key(id, entity);
            var health = body.GetComponent<HealthManager>();
            var states = body.GetComponents<PlayMakerFSM>().GroupBy(fsm => fsm.FsmName).ToDictionary(g => g.Key, g => g.First().ActiveStateName);
            foreach (var pair in states)
            {
                var machine = key + "/" + pair.Key;
                if (_lastStates.TryGetValue(machine, out var last) && last == pair.Value) continue;
                _lastStates[machine] = pair.Value;
                // Only the copy that runs a body sees its real states; a replica's machines are switched off.
                if (original) Write("state", $"\"entity\":{HandoverChaos.Json(key)},\"fsm\":{HandoverChaos.Json(pair.Key)},\"from\":{HandoverChaos.Json(last)},\"to\":{HandoverChaos.Json(pair.Value)}");
            }

            var boss = _bosses.Any(name => Named(body, name));
            if (boss) Pulse(key, entity, body, original, health, now);
            if (health != null && health.isDead && boss && _deadBosses.Add(key))
            {
                Write("bossDead", $"\"entity\":{HandoverChaos.Json(key)}");
                if (_bosses.All(name => _deadBosses.Any(dead => dead.Contains(name)))) _monitor.BossDied(now);
            }

            if (!original) return;
            var rigidbody = body.GetComponent<Rigidbody2D>();
            var solid = body.GetComponents<Collider2D>().Any(collider => collider.enabled && !collider.isTrigger);
            var at = body.transform.position;
            var gm = GameManager.instance;
            Report(_monitor.Observe(now, new BodySample
            {
                Entity = key,
                HasHealth = health != null,
                Health = health == null ? 0 : health.hp,
                Dead = health != null && health.isDead,
                Shown = body.activeInHierarchy,
                Falling = rigidbody != null && !rigidbody.isKinematic && rigidbody.gravityScale > 0f && !solid,
                OutOfRoom = gm != null && (at.y < -RoomMargin || at.x < -RoomMargin || at.x > gm.sceneWidth + RoomMargin),
                States = states,
            }));
        }

        private void Hazards(IDictionary entities, float now)
        {
            var bodies = new HashSet<GameObject>();
            foreach (DictionaryEntry entry in entities)
            {
                var pair = entry.Value.GetType().GetProperty("Object").GetValue(entry.Value, null);
                foreach (var side in new[] { "Host", "Client" })
                {
                    var body = (GameObject)pair.GetType().GetProperty(side).GetValue(pair, null);
                    if (body != null) bodies.Add(body);
                }
            }

            var seen = new HashSet<string>();
            foreach (var hazard in FindObjectsOfType<DamageHero>())
            {
                if (hazard.damageDealt <= 0 || !hazard.enabled) continue;
                // Hitboxes of entities move with their body and are judged with it.
                if (bodies.Any(body => hazard.transform.IsChildOf(body.transform))) continue;
                var id = hazard.GetInstanceID();
                var key = hazard.name + "#" + id.ToString(CultureInfo.InvariantCulture);
                seen.Add(key);
                var at = hazard.transform.position;
                Report(_monitor.ObserveHazard(now, key, _roomHazards.Contains(id), at.x, at.y));
            }

            foreach (var gone in _liveHazards.Where(key => !seen.Contains(key)).ToList()) _monitor.HazardGone(gone);
            _liveHazards.Clear();
            _liveHazards.UnionWith(seen);
        }

        /// <summary>
        /// Feeds the boss's progress with what this copy knows whatever its role: the original's machines when it runs
        /// the room, otherwise the states HKMP keeps for a handover, which are the host's. Once a second the same values
        /// are written as a pulse, so a failure below every limit can still be read from the log.
        /// </summary>
        private void Pulse(string key, object entity, GameObject body, bool original, HealthManager health, float now)
        {
            var state = original
                ? string.Join(";", body.GetComponents<PlayMakerFSM>().Select(fsm => fsm.FsmName + "=" + fsm.ActiveStateName))
                : SnapshotStates(entity);
            // Many bosses take hits through a trigger collider, which the nail reaches like any other.
            var hittable = body.GetComponents<Collider2D>().Any(collider => collider.enabled);
            var solid = body.GetComponents<Collider2D>().Any(collider => collider.enabled && !collider.isTrigger);
            var renderer = body.GetComponent<MeshRenderer>();
            var shown = body.activeInHierarchy && (renderer == null || renderer.enabled);
            var invincible = health != null && health.IsInvincible;
            var at = body.transform.position;
            Report(_progress.Observe(now, new BossPulse
            {
                Entity = key,
                State = state,
                Health = health == null ? 0 : health.hp,
                Dead = health != null && health.isDead,
                X = at.x,
                Y = at.y,
                Reachable = shown && hittable && !invincible,
            }));
            var record = _progress.Bosses[key];
            var without = now - record.LastProgress;
            if (_stopAfter > 0f && _fight && AbortReason == null && without > NoProgressSeconds + _stopAfter)
            {
                AbortReason = FormattableString.Invariant($"{key} made no progress for {without:0.0} s, in {record.State}");
                Write("abort", $"\"reason\":{HandoverChaos.Json(AbortReason)}");
            }
            if (_lastPulse.TryGetValue(key, out var last) && now - last < PulseSeconds) return;
            _lastPulse[key] = now;
            Write("pulse", string.Join(",", new[] {
                $"\"entity\":{HandoverChaos.Json(key)}", $"\"source\":\"{(original ? "original" : "snapshot")}\"",
                $"\"host\":{Bool(_host == true)}", $"\"takes\":{_takes}", $"\"fight\":{Bool(_fight)}",
                $"\"state\":{HandoverChaos.Json(state)}",
                $"\"inState\":{(now - record.StateSince).ToString("0.0", CultureInfo.InvariantCulture)}",
                $"\"noProgress\":{(now - record.LastProgress).ToString("0.0", CultureInfo.InvariantCulture)}",
                $"\"hp\":{(health == null ? "null" : health.hp.ToString(CultureInfo.InvariantCulture))}",
                $"\"invincible\":{Bool(invincible)}", $"\"hittable\":{Bool(hittable)}", $"\"solid\":{Bool(solid)}", $"\"shown\":{Bool(shown)}",
                $"\"at\":{HandoverChaos.Json(at.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + at.y.ToString("0.0", CultureInfo.InvariantCulture))}",
                $"\"indicator\":{HandoverChaos.Json(Indicator())}",
                $"\"knights\":{HandoverChaos.Json(Knights())}",
            }));
        }

        /// <summary>
        /// Where every knight stands as this copy sees it: its own and each other player's, with the scene of those
        /// elsewhere. A boss that waits for a knight in range only reacts to the ones its copy can place.
        /// </summary>
        private static string Knights()
        {
            var hero = HeroController.instance;
            var all = new List<string>();
            if (hero != null) all.Add("self " + Point(hero.transform.position));
            try
            {
                foreach (var player in HkmpMenu.Find().ClientManager.Players)
                {
                    all.Add(player.Username + " " + (player.IsInLocalScene && player.PlayerObject != null
                        ? Point(player.PlayerObject.transform.position) : "elsewhere"));
                }
            }
            catch (Exception error) when (error is NullReferenceException || error is InvalidOperationException)
            {
                all.Add("players unknown");
            }
            return string.Join(" | ", all);
        }

        private static string Point(Vector3 at) =>
            at.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + at.y.ToString("0.0", CultureInfo.InvariantCulture);

        /// <summary>How the fight's waiting band looks on this copy: count, shown alpha, target alpha and title.</summary>
        private static string Indicator()
        {
            var all = FindObjectsOfType<Sincroniza.Client.Barrier.WaitingIndicator>();
            return string.Join(" | ", all.Select(indicator =>
            {
                var type = indicator.GetType();
                var group = indicator.GetComponent<CanvasGroup>();
                var target = (float)Field(type, "_targetAlpha").GetValue(indicator);
                var title = (UnityEngine.UI.Text)Field(type, "_title").GetValue(indicator);
                return FormattableString.Invariant($"alpha {group.alpha:0.00} target {target:0.00} title {title.text}");
            })) + $" ({all.Length})";
        }

        /// <summary>The state of each of the original's machines as the host last published it.</summary>
        private static string SnapshotStates(object entity)
        {
            var type = entity.GetType();
            var fsms = Field(type, "_fsms").GetValue(entity);
            var hosts = (IList)fsms.GetType().GetProperty("Host").GetValue(fsms, null);
            var snapshots = (IList)Field(type, "_fsmSnapshots").GetValue(entity);
            var parts = new List<string>();
            for (var i = 0; i < hosts.Count && i < snapshots.Count; i++)
            {
                var snapshot = snapshots[i];
                var state = snapshot.GetType().GetProperty("CurrentState", Instance)?.GetValue(snapshot, null);
                parts.Add(((PlayMakerFSM)hosts[i]).FsmName + "=" + state);
            }
            return string.Join(";", parts);
        }

        private void Report(IList<Finding> found)
        {
            foreach (var finding in found)
            {
                _findings.Add(finding);
                Capture(finding);
                Write("finding", $"\"code\":\"{finding.Code}\",\"key\":{HandoverChaos.Json(finding.Key)},\"detail\":{HandoverChaos.Json(finding.Detail)},\"host\":{(_host == true ? "true" : "false")}");
            }
        }

        /// <summary>
        /// The first finding of each kind leaves a screenshot and a mark in the flight recorder, which keeps the last
        /// 60 seconds of every copy in the room, so the moment can be seen and replayed rather than only read.
        /// </summary>
        private void Capture(Finding finding)
        {
            if (!_captured.Add(finding.Code)) return;
            var name = $"finding-{finding.Code}-{DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture)}.png";
            try { ScreenCapture.CaptureScreenshot(Path.Combine(_folder, name)); } catch (Exception) { }
            var recorder = Sincroniza.Client.Diagnostics.FlightRecorder.Current;
            try { if (recorder != null && recorder.Collecting) recorder.MarkProblem(); } catch (Exception) { }
            Write("capture", $"\"code\":\"{finding.Code}\",\"screenshot\":{HandoverChaos.Json(name)},\"flight\":{Bool(recorder != null && recorder.Collecting)}");
        }

        private static string Describe(GameObject body)
        {
            var health = body.GetComponent<HealthManager>();
            var rigidbody = body.GetComponent<Rigidbody2D>();
            var collider = body.GetComponent<Collider2D>();
            var renderer = body.GetComponent<MeshRenderer>();
            var states = string.Join(";", body.GetComponents<PlayMakerFSM>().Select(fsm => fsm.FsmName + "=" + fsm.ActiveStateName));
            var at = body.transform.position;
            return string.Join(",", new[] {
                $"\"states\":{HandoverChaos.Json(states)}",
                $"\"shown\":{Bool(body.activeInHierarchy)}",
                $"\"hp\":{(health == null ? "null" : health.hp.ToString(CultureInfo.InvariantCulture))}",
                $"\"dead\":{Bool(health != null && health.isDead)}",
                $"\"invincible\":{Bool(health != null && health.IsInvincible)}",
                $"\"collider\":{(collider == null ? "null" : Bool(collider.enabled))}",
                $"\"renderer\":{(renderer == null ? "null" : Bool(renderer.enabled))}",
                $"\"kinematic\":{(rigidbody == null ? "null" : Bool(rigidbody.isKinematic))}",
                $"\"gravity\":{(rigidbody == null ? "null" : rigidbody.gravityScale.ToString("0.###", CultureInfo.InvariantCulture))}",
                $"\"velocity\":{(rigidbody == null ? "null" : HandoverChaos.Json(rigidbody.velocity.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + rigidbody.velocity.y.ToString("0.0", CultureInfo.InvariantCulture)))}",
                $"\"at\":{HandoverChaos.Json(at.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + at.y.ToString("0.0", CultureInfo.InvariantCulture))}",
            });
        }

        private static string Bool(bool value) => value ? "true" : "false";

        private static bool Named(GameObject body, string name) => body.name == name || body.name == name + "(Clone)";

        private static string Key(ushort id, object entity) =>
            id.ToString(CultureInfo.InvariantCulture) + " " + entity.GetType().GetProperty("Type").GetValue(entity, null);

        /// <summary>The body this copy shows for the entity: the original when it runs it, otherwise the replica.</summary>
        private static GameObject Running(object entity, out bool original)
        {
            var type = entity.GetType();
            var pair = type.GetProperty("Object").GetValue(entity, null);
            original = !(bool)Field(type, "_isControlled").GetValue(entity);
            return (GameObject)pair.GetType().GetProperty(original ? "Host" : "Client").GetValue(pair, null);
        }

        private static IDictionary Entities(object manager)
        {
            var entityManager = Field(manager.GetType(), "_entityManager").GetValue(manager);
            return (IDictionary)Field(entityManager.GetType(), "_entities").GetValue(entityManager);
        }

        private static FieldInfo Field(Type type, string name)
        {
            for (; type != null; type = type.BaseType)
            {
                var field = type.GetField(name, Instance);
                if (field != null) return field;
            }
            throw new MissingFieldException(name);
        }

        private void Write(string kind, string fields)
        {
            var line = $"{{\"wall\":\"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)}\",\"t\":{Time.unscaledTime.ToString("0.000", CultureInfo.InvariantCulture)},\"kind\":\"{kind}\",{fields}}}";
            try { File.AppendAllText(_file, line + Environment.NewLine); } catch (Exception) { }
        }
    }
}
