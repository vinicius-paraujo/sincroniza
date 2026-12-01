using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Hkmp.Api.Client;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Diagnostics;
using Sincroniza.Client.Spectating;
using Sincroniza.Debug.Core;
using Sincroniza.Debug.Core.Handover;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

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
        HandoverWatch watch = new GameObject("Sincroniza handover watch").AddComponent<HandoverWatch>();
        UnityEngine.Object.DontDestroyOnLoad(watch.gameObject);
        watch.Begin(_folder, _bosses, _stopAfter);
    }

    public StepResult Poll() => StepResult.Succeeded("writing " + Path.Combine(_folder, "handover-watch.jsonl"));
}

/// <summary>
/// Stops the watch and reports what it found. By default findings are recorded, not judged, because the battery
/// measures how often they happen; with <c>fail</c> a finding fails the case. With <c>require</c>, a list of
/// <c>machine=state</c>, each entry possibly several alternatives separated by a bar, the case fails unless the
/// watched bodies went through each entry, so a boss that never left one state cannot pass for one that fought.
/// </summary>
public sealed class HandoverVerdictStep : IStep
{
    private readonly bool _fail;
    private readonly string[] _require;

    public HandoverVerdictStep(bool fail, string[] require) { _fail = fail; _require = require ?? new string[0]; }

    public string Description => "summarise the changes of scene host";
    public void Start() { }

    public StepResult Poll()
    {
        WatchSummary summary = HandoverWatch.Stop();
        if (summary == null) return StepResult.Failed("the handover watch was not running");
        // Alternatives are separated by a bar: a turret fires to whichever side the knight stands on.
        string[] missing = _require.Where(any => !any.Split('|').Any(state => summary.States.Contains(state.Trim()))).ToArray();
        if (missing.Length > 0) return StepResult.Failed($"never reached {string.Join(", ", missing)}; {summary.Text}");
        return _fail && summary.Findings > 0 ? StepResult.Failed(summary.Text) : StepResult.Succeeded(summary.Text);
    }
}

internal sealed class WatchSummary
{
    public int Findings;
    public string Text;
    public HashSet<string> States = new HashSet<string>();
}

internal sealed class HandoverWatch : MonoBehaviour
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const float RoomMargin = 8f;
    private const float NoProgressSeconds = 10f;
    private static HandoverWatch s_current;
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
    private readonly HashSet<string> _seenStates = new HashSet<string>();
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
        s_current = this;
        Write("start", $"\"bosses\":{HandoverChaos.Json(string.Join(",", bosses))}");
    }

    public static WatchSummary Stop()
    {
        AbortReason = null;
        if (s_current == null) return null;
        HandoverWatch watch = s_current;
        List<Finding> findings = watch._findings;
        string codes = string.Join(", ", findings.GroupBy(f => f.Code).Select(g => $"{g.Key} {g.Count()}"));
        // The worst each boss went through is declared even when no limit was crossed.
        string bosses = string.Join("; ", watch._progress.Summary());
        string text = $"took the room {watch._takes} times, lost it {watch._losses} times; findings: {(findings.Count == 0 ? "none" : codes)}; {bosses}";
        watch.Write("stop", $"\"takes\":{watch._takes},\"losses\":{watch._losses},\"findings\":{findings.Count},\"bosses\":{HandoverChaos.Json(bosses)}");
        Destroy(watch.gameObject);
        s_current = null;
        return new WatchSummary { Findings = findings.Count, Text = text, States = watch._seenStates };
    }

    private void Update()
    {
        try
        {
            // A dead or busy knight does not stop the room: the host's death is exactly when the room changes
            // hands, so only a scene transition, when no room exists, pauses the watch.
            GameManager gm = GameManager.instance;
            if (gm == null || gm.IsInSceneTransition || HeroController.instance == null) return;
            var menu = HkmpMenu.Find();
            if (!menu.Connected) return;
            float now = Time.unscaledTime;
            if (_scene != Game.Scene) RoomChanged();
            IDictionary entities = Entities(menu.ClientManager);
            if (entities == null) return;
            Role(menu.ClientManager.IsSceneHost, now, entities);
            Fight(now);
            foreach (DictionaryEntry entry in entities) Body((ushort)entry.Key, entry.Value, now);
            Hazards(entities, now);
            Corpses(now);
            Report(_monitor.Tick(now));
        }
        catch (Exception e)
        {
            // A failing sample repeats every frame; each distinct error is written once.
            string message = e.GetType().Name + ": " + e.Message;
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
        foreach (DamageHero hazard in FindObjectsOfType<DamageHero>()) _roomHazards.Add(hazard.GetInstanceID());
        Write("room", $"\"scene\":{HandoverChaos.Json(_scene)}");
    }

    private void Role(bool host, float now, IDictionary entities)
    {
        if (_host == host) return;
        bool first = _host == null;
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
            GameObject body = Running(entry.Value, out bool original);
            if (!original || body == null) continue;
            Write("took", $"\"n\":{_takes},\"entity\":{HandoverChaos.Json(Key((ushort)entry.Key, entry.Value))},{Describe(body)}");
        }
    }

    private void Fight(float now)
    {
        bool active = FindObjectOfType<SpectatorClient>()?.Fight?.Active == true;
        if (active == _fight) return;
        _fight = active;
        _monitor.FightActive(active, now);
        _progress.FightActive(active, now);
        Write("fight", "\"active\":" + (active ? "true" : "false"));
    }

    private void Body(ushort id, object entity, float now)
    {
        GameObject body = Running(entity, out bool original);
        if (body == null) return;
        string key = Key(id, entity);
        HealthManager health = body.GetComponent<HealthManager>();
        var states = body.GetComponents<PlayMakerFSM>().GroupBy(fsm => fsm.FsmName).ToDictionary(g => g.Key, g => g.First().ActiveStateName);
        foreach (KeyValuePair<string, string> pair in states)
        {
            string machine = key + "/" + pair.Key;
            if (_lastStates.TryGetValue(machine, out string last) && last == pair.Value) continue;
            _lastStates[machine] = pair.Value;
            // Only the copy that runs a body sees its real states; a replica's machines are switched off.
            if (original) _seenStates.Add(pair.Key + "=" + pair.Value);
            if (original) Write("state", $"\"entity\":{HandoverChaos.Json(key)},\"fsm\":{HandoverChaos.Json(pair.Key)},\"from\":{HandoverChaos.Json(last)},\"to\":{HandoverChaos.Json(pair.Value)}");
        }

        bool boss = _bosses.Any(name => Named(body, name));
        if (boss) Pulse(key, entity, body, original, health, now);
        if (health != null && health.isDead && boss && _deadBosses.Add(key))
        {
            Write("bossDead", $"\"entity\":{HandoverChaos.Json(key)}");
            if (_bosses.All(name => _deadBosses.Any(dead => dead.Contains(name)))) _monitor.BossDied(now);
        }

        if (!original) return;
        Rigidbody2D rigidbody = body.GetComponent<Rigidbody2D>();
        bool solid = body.GetComponents<Collider2D>().Any(collider => collider.enabled && !collider.isTrigger);
        Vector3 at = body.transform.position;
        GameManager gm = GameManager.instance;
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
            object pair = entry.Value.GetType().GetProperty("Object").GetValue(entry.Value, null);
            foreach (string side in new[] { "Host", "Client" })
            {
                var body = (GameObject)pair.GetType().GetProperty(side).GetValue(pair, null);
                if (body != null) bodies.Add(body);
            }
        }

        var seen = new HashSet<string>();
        foreach (DamageHero hazard in FindObjectsOfType<DamageHero>())
        {
            if (hazard.damageDealt <= 0 || !hazard.enabled) continue;
            // Hitboxes of entities move with their body and are judged with it.
            if (bodies.Any(body => hazard.transform.IsChildOf(body.transform))) continue;
            int id = hazard.GetInstanceID();
            string key = hazard.name + "#" + id.ToString(CultureInfo.InvariantCulture);
            seen.Add(key);
            Vector3 at = hazard.transform.position;
            Report(_monitor.ObserveHazard(now, key, _roomHazards.Contains(id), at.x, at.y));
        }

        foreach (string gone in _liveHazards.Where(key => !seen.Contains(key)).ToList()) _monitor.HazardGone(gone);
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
        string state = original
            ? string.Join(";", body.GetComponents<PlayMakerFSM>().Select(fsm => fsm.FsmName + "=" + fsm.ActiveStateName))
            : SnapshotStates(entity);
        // Many bosses take hits through a trigger collider, which the nail reaches like any other.
        bool hittable = body.GetComponents<Collider2D>().Any(collider => collider.enabled);
        bool solid = body.GetComponents<Collider2D>().Any(collider => collider.enabled && !collider.isTrigger);
        MeshRenderer renderer = body.GetComponent<MeshRenderer>();
        bool shown = body.activeInHierarchy && (renderer == null || renderer.enabled);
        bool invincible = health != null && health.IsInvincible;
        Vector3 at = body.transform.position;
        Report(_progress.Observe(now, new BossPulse
        {
            Entity = key,
            State = state,
            Health = health == null ? 0 : health.hp,
            Dead = health != null && health.isDead,
            X = at.x,
            Y = at.y,
            Reachable = shown && hittable && !invincible,
            // Only a body with health is fought; a watched arena controller or needle waits by design while off
            // or between waves, and is followed without being judged.
            Active = body.activeInHierarchy && health != null,
        }));
        BossRecord record = _progress.Bosses[key];
        double without = now - record.LastProgress;
        if (_stopAfter > 0f && _fight && AbortReason == null && without > NoProgressSeconds + _stopAfter)
        {
            AbortReason = FormattableString.Invariant($"{key} made no progress for {without:0.0} s, in {record.State}");
            Write("abort", $"\"reason\":{HandoverChaos.Json(AbortReason)}");
        }
        if (_lastPulse.TryGetValue(key, out float last) && now - last < PulseSeconds) return;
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
            $"\"ints\":{HandoverChaos.Json(Ints(body))}",
            $"\"ranges\":{HandoverChaos.Json(Ranges(body))}",
        }));
    }

    /// <summary>
    /// The alert ranges a body's machines hold, such as the one a burrowed boss waits on before rising: whether
    /// each one believes the knight is inside, whether it can notice at all, and whether the knight really overlaps it.
    /// </summary>
    private static string Ranges(GameObject body) => string.Join(";", body.GetComponents<PlayMakerFSM>()
        .SelectMany(fsm => fsm.FsmVariables.ObjectVariables.Where(variable => variable.Value is AlertRange)
            .Select(variable => fsm.FsmName + "." + variable.Name + "=" + Range((AlertRange)variable.Value))));

    private static string Range(AlertRange range)
    {
        if (range == null) return "missing";
        Collider2D[] colliders = range.GetComponents<Collider2D>();
        Collider2D hero = HeroController.instance == null ? null : HeroController.instance.GetComponent<Collider2D>();
        bool overlaps = hero != null && colliders.Any(collider => collider.enabled && collider.IsTouching(hero));
        bool bounds = hero != null && colliders.Any(collider => collider.bounds.Intersects(hero.bounds));
        Vector3 at = range.transform.position;
        return $"inRange {range.IsHeroInRange}, active {range.gameObject.activeInHierarchy}, enabled {string.Join("/", colliders.Select(c => c.enabled ? "1" : "0"))}, " +
            $"parent {(range.transform.parent == null ? "none" : range.transform.parent.name)}, at {at.x.ToString("0.0", CultureInfo.InvariantCulture)},{at.y.ToString("0.0", CultureInfo.InvariantCulture)}, " +
            $"touching {overlaps}, bounds {bounds}";
    }

    /// <summary>
    /// The whole-number variables of a body's machines, such as an arena's count of enemies left, which decide
    /// when a fight ends and travel to a new host only inside the machine's snapshot.
    /// </summary>
    private static string Ints(GameObject body) => string.Join(";", body.GetComponents<PlayMakerFSM>()
        .SelectMany(fsm => fsm.FsmVariables.IntVariables.Select(variable => fsm.FsmName + "." + variable.Name + "=" + variable.Value)));

    private float _lastCorpses = -1f;
    private string _corpses;

    /// <summary>
    /// The room's corpses, switched on or off, with the state of their machines. A corpse is not an entity, yet some
    /// release enemies the arena counts, such as Gruz Mother's young; it is written whenever it changes.
    /// </summary>
    private void Corpses(float now)
    {
        if (now - _lastCorpses < PulseSeconds) return;
        _lastCorpses = now;
        string corpses = string.Join("; ", Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(go => go.scene.name == Game.Scene && go.name.Contains("Corpse"))
            .Select(go => go.name + (go.activeInHierarchy ? " on " : " off ") + Point(go.transform.position) + " " +
                string.Join(",", go.GetComponents<PlayMakerFSM>().Select(fsm => fsm.FsmName + "=" + fsm.ActiveStateName)))
            .OrderBy(text => text));
        if (corpses == _corpses) return;
        _corpses = corpses;
        Write("corpses", $"\"list\":{HandoverChaos.Json(corpses)}");
    }

    /// <summary>
    /// Where every knight stands as this copy sees it: its own and each other player's, with the scene of those
    /// elsewhere. A boss that waits for a knight in range only reacts to the ones its copy can place.
    /// </summary>
    private static string Knights()
    {
        HeroController hero = HeroController.instance;
        var all = new List<string>();
        if (hero != null) all.Add("self " + Point(hero.transform.position));
        try
        {
            foreach (IClientPlayer player in HkmpMenu.Find().ClientManager.Players)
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
        WaitingIndicator[] all = FindObjectsOfType<Sincroniza.Client.Barrier.WaitingIndicator>();
        return string.Join(" | ", all.Select(indicator =>
        {
            Type type = indicator.GetType();
            CanvasGroup group = indicator.GetComponent<CanvasGroup>();
            float target = (float)Field(type, "_targetAlpha").GetValue(indicator);
            var title = (UnityEngine.UI.Text)Field(type, "_title").GetValue(indicator);
            return FormattableString.Invariant($"alpha {group.alpha:0.00} target {target:0.00} title {title.text}");
        })) + $" ({all.Length})";
    }

    /// <summary>The state of each of the original's machines as the host last published it.</summary>
    internal static string SnapshotStates(object entity)
    {
        Type type = entity.GetType();
        object fsms = Field(type, "_fsms").GetValue(entity);
        var hosts = (IList)fsms.GetType().GetProperty("Host").GetValue(fsms, null);
        var snapshots = (IList)Field(type, "_fsmSnapshots").GetValue(entity);
        var parts = new List<string>();
        for (int i = 0; i < hosts.Count && i < snapshots.Count; i++)
        {
            object snapshot = snapshots[i];
            object state = snapshot.GetType().GetProperty("CurrentState", Instance)?.GetValue(snapshot, null);
            parts.Add(((PlayMakerFSM)hosts[i]).FsmName + "=" + state);
        }
        return string.Join(";", parts);
    }

    private void Report(IList<Finding> found)
    {
        foreach (Finding finding in found)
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
        string name = $"finding-{finding.Code}-{DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture)}.png";
        try { ScreenCapture.CaptureScreenshot(Path.Combine(_folder, name)); } catch (Exception) { }
        FlightRecorder recorder = Sincroniza.Client.Diagnostics.FlightRecorder.Current;
        try { if (recorder != null && recorder.Collecting) recorder.MarkProblem(); } catch (Exception) { }
        Write("capture", $"\"code\":\"{finding.Code}\",\"screenshot\":{HandoverChaos.Json(name)},\"flight\":{Bool(recorder != null && recorder.Collecting)}");
    }

    private static string Describe(GameObject body)
    {
        HealthManager health = body.GetComponent<HealthManager>();
        Rigidbody2D rigidbody = body.GetComponent<Rigidbody2D>();
        Collider2D collider = body.GetComponent<Collider2D>();
        MeshRenderer renderer = body.GetComponent<MeshRenderer>();
        string states = string.Join(";", body.GetComponents<PlayMakerFSM>().Select(fsm => fsm.FsmName + "=" + fsm.ActiveStateName));
        Vector3 at = body.transform.position;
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
    internal static GameObject Running(object entity, out bool original)
    {
        Type type = entity.GetType();
        object pair = type.GetProperty("Object").GetValue(entity, null);
        original = (bool)type.GetProperty("IsHost", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(entity);
        return (GameObject)pair.GetType().GetProperty(original ? "Host" : "Client").GetValue(pair, null);
    }

    internal static IDictionary Entities(object manager)
    {
        object entityManager = Field(manager.GetType(), "_entityManager").GetValue(manager);
        return (IDictionary)Field(entityManager.GetType(), "_entities").GetValue(entityManager);
    }

    private static FieldInfo Field(Type type, string name)
    {
        for (; type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, Instance);
            if (field != null) return field;
        }
        throw new MissingFieldException(name);
    }

    private void Write(string kind, string fields)
    {
        string line = $"{{\"wall\":\"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)}\",\"t\":{Time.unscaledTime.ToString("0.000", CultureInfo.InvariantCulture)},\"kind\":\"{kind}\",{fields}}}";
        try { File.AppendAllText(_file, line + Environment.NewLine); } catch (Exception) { }
    }
}
