using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Sincroniza.Debug.Core;
using Sincroniza.Debug.Core.Survey;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Watches the room for a while and writes to <c>spawns/&lt;scene&gt;-&lt;copy&gt;.jsonl</c> every body with health
/// that came into play after the step started, such as a mother's young or a summoner's flies, and whether HKMP
/// tracks it. Young are often made in advance and kept switched off, in a pool or under their mother, so a body
/// counts when it is switched on during the watch, whether or not it existed before.
/// </summary>
public sealed class SurveySpawnsStep : IStep
{
    private const float ReadInterval = 0.5f;
    private readonly string _folder, _copy;
    private readonly float _seconds;
    private readonly HashSet<int> _present = new HashSet<int>();
    // Bodies switched on when the baseline step ran, so that a watch that follows a kill still counts what the kill
    // let out.
    private static HashSet<int> _baseline;
    private readonly Dictionary<int, Sighting> _seen = new Dictionary<int, Sighting>();
    private float _end, _nextRead;
    private bool _started;

    public SurveySpawnsStep(string folder, string copy, float seconds)
    {
        _folder = folder;
        _copy = copy;
        _seconds = seconds;
    }

    public string Description => $"survey enemies spawned during {_seconds:0} s ({_copy})";
    public void Start() { }

    public StepResult Poll()
    {
        if (!Game.InGame) return StepResult.Waiting(Game.Describe());
        if (!_started)
        {
            if (_baseline != null) _present.UnionWith(_baseline);
            else foreach (HealthManager body in Object.FindObjectsOfType<HealthManager>()) _present.Add(body.gameObject.GetInstanceID());
            _baseline = null;
            _end = Time.unscaledTime + _seconds;
            _started = true;
        }
        if (Time.unscaledTime >= _nextRead)
        {
            _nextRead = Time.unscaledTime + ReadInterval;
            Read();
        }
        if (Time.unscaledTime < _end) return StepResult.Waiting($"{_seen.Count} spawned so far");
        return Finish();
    }

    private void Read()
    {
        var room = RoomReading.Take();
        foreach (HealthManager body in Object.FindObjectsOfType<HealthManager>())
        {
            GameObject obj = body.gameObject;
            int key = obj.GetInstanceID();
            if (_present.Contains(key)) continue;
            EnemyReading enemy = room.Enemies.FirstOrDefault(reading => reading.Original == obj || reading.Replica == obj);
            if (!_seen.TryGetValue(key, out Sighting sighting))
            {
                sighting = new Sighting { Name = obj.name, Parent = obj.transform.parent?.name };
                _seen[key] = sighting;
            }
            // A spawn is registered a moment after it appears, so a later reading may find it tracked.
            if (enemy?.Id != null)
            {
                sighting.Id = enemy.Id;
                sighting.Role = enemy.Role.ToString();
            }
        }
    }

    private StepResult Finish()
    {
        string folder = Path.Combine(_folder, "spawns");
        Directory.CreateDirectory(folder);
        File.WriteAllLines(Path.Combine(folder, $"{Game.Scene}-{_copy}.jsonl"), _seen.Values.Select(sighting => sighting.ToJson(Game.Scene, _copy)));
        string kinds = string.Join(", ", _seen.Values.GroupBy(sighting => Kind(sighting.Name)).OrderBy(group => group.Key)
            .Select(group => $"{group.Key} {group.Count(s => s.Id != null)}/{group.Count()} tracked"));
        return StepResult.Succeeded($"{_seen.Count} spawned in {Game.Scene}" + (kinds.Length == 0 ? "" : ": " + kinds));
    }

    // Pooled copies carry suffixes such as "(Clone)" or " (3)"; the kind is the name without them.
    private static string Kind(string name)
    {
        string kind = name.Replace("(Clone)", "").Trim();
        int bracket = kind.IndexOf(" (", System.StringComparison.Ordinal);
        return bracket > 0 ? kind.Substring(0, bracket) : kind;
    }

    /// <summary>Takes the bodies switched on now as what the next watch leaves out.</summary>
    public static void MarkBaseline() =>
        _baseline = new HashSet<int>(Object.FindObjectsOfType<HealthManager>().Select(body => body.gameObject.GetInstanceID()));

    private sealed class Sighting
    {
        public string Name, Parent, Role;
        public ushort? Id;

        public string ToJson(string scene, string copy) => string.Format(CultureInfo.InvariantCulture,
            "{{\"scene\":\"{0}\",\"copy\":\"{1}\",\"go\":\"{2}\",\"kind\":\"{3}\",\"parent\":{4},\"id\":{5},\"role\":{6}}}",
            scene, copy, Name, Kind(Name), Parent == null ? "null" : $"\"{Parent}\"", Id?.ToString() ?? "null", Role == null ? "null" : $"\"{Role}\"");
    }
}
