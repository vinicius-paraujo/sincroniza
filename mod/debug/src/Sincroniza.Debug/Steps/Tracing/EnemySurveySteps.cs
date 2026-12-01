using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Sincroniza.Debug.Core;
using Sincroniza.Debug.Core.Survey;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Samples, for a window, every entity of the given kinds as this copy shows it, and writes the survey for the
/// other copy to compare. With a reference path, the scene host also keeps the survey as the room's control.
/// </summary>
public sealed class SurveyEnemiesStep : IStep
{
    private const double SampleSeconds = 0.1;
    private readonly EnemyKinds _kinds;
    private readonly string[] _kindNames, _parts;
    private readonly float _seconds;
    private readonly string _path, _reference;
    private readonly MotionStates _motion = new MotionStates();
    private readonly EnemySurvey _survey = new EnemySurvey();
    private float _until = -1f, _startedAt;
    private int _startFrame;
    private double _nextSample;

    /// <param name="parts">Names of the loose parts to record, those taken out of a body included.</param>
    /// <param name="reference">Where the scene host keeps the survey as the control; null to keep none.</param>
    public SurveyEnemiesStep(string[] kinds, string[] parts, float seconds, string path, string reference)
    {
        _kindNames = kinds;
        _kinds = new EnemyKinds(kinds);
        _parts = parts;
        _seconds = seconds;
        _path = path;
        _reference = reference;
    }

    public string Description => $"survey {string.Join(", ", _kindNames)} for {_seconds} s";

    public void Start() { }

    public StepResult Poll()
    {
        var menu = HkmpMenu.Find();
        if (!Game.InGame || !menu.Connected) return StepResult.Waiting("not in a connected room");
        IDictionary entities = HandoverWatch.Entities(menu.ClientManager);
        if (entities == null) return StepResult.Waiting("no entities yet");
        float now = Time.unscaledTime;
        if (_until < 0f)
        {
            _until = now + _seconds;
            _startedAt = now;
            _startFrame = Time.frameCount;
        }

        bool sample = now >= _nextSample;
        if (sample) _nextSample = now + SampleSeconds;
        foreach (DictionaryEntry entry in entities) Observe((ushort)entry.Key, entry.Value, now, sample);
        if (now < _until) return StepResult.Waiting($"{_survey.Samples.Count} samples");

        Finish(menu.ClientManager.IsSceneHost, entities);
        // Some enemies, such as Tiktiks, undo any step longer than a set distance in one frame, so a slow copy
        // shows them stuck; the frame rate tells such a stop from one HKMP causes.
        float framesPerSecond = (Time.frameCount - _startFrame) / Math.Max(now - _startedAt, 0.001f);
        return StepResult.Succeeded($"{framesPerSecond:F0} frames/s, {_survey.Samples.Count} samples, {_survey.VisibleCount} enemies, parts " +
            $"{string.Join(" ", _survey.Parts.Select(part => part.Name))}; states {string.Join(", ", _survey.States.OrderBy(s => s))}");
    }

    private void Observe(ushort id, object entity, float now, bool sample)
    {
        GameObject body = HandoverWatch.Running(entity, out bool original);
        if (body == null || !_kinds.Matches(body.name) || !body.activeInHierarchy) return;

        // Only the copy that runs a body sees its machines; another copy reads the states the host last published.
        IEnumerable<string> states = original
            ? body.GetComponents<PlayMakerFSM>().Select(fsm => fsm.FsmName + "=" + fsm.ActiveStateName)
            : HandoverWatch.SnapshotStates(entity).Split(';').Where(state => state.Length > 0);
        _survey.States.UnionWith(states);

        MeshRenderer renderer = body.GetComponent<MeshRenderer>();
        Vector3 at = body.transform.position, scale = body.transform.lossyScale;
        _survey.States.UnionWith(_motion.Observe(new BodyFrame
        {
            Id = id,
            Time = now,
            X = at.x,
            Y = at.y,
            RotationZ = body.transform.eulerAngles.z,
            ScaleX = scale.x,
            Drawn = renderer == null ? (bool?)null : renderer.enabled,
        }));

        if (!sample) return;
        _survey.Samples.Add(new EnemySample
        {
            Ms = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Id = id,
            Name = body.name.Replace("(Clone)", ""),
            X = at.x,
            Y = at.y,
            ScaleX = scale.x,
            ScaleY = scale.y,
            ActiveCopies = ActiveCopies(entity),
        });
    }

    private static int ActiveCopies(object entity)
    {
        object pair = entity.GetType().GetProperty("Object").GetValue(entity, null);
        return new[] { "Host", "Client" }
            .Select(side => (GameObject)pair.GetType().GetProperty(side).GetValue(pair, null))
            .Count(go => go != null && go.activeInHierarchy);
    }

    private void Finish(bool host, IDictionary entities)
    {
        _survey.Host = host;
        var room = UnityEngine.Object.FindObjectsOfType<Transform>()
            .Select(transform => transform.gameObject)
            .Where(go => go.scene.name == Game.Scene || go.scene.name == Game.Scene + "_boss")
            .ToList();
        _survey.VisibleCount = room.Count(go => _kinds.Matches(go.name));
        _survey.Parts = room.Where(go => _parts.Contains(go.name) && BelongsToSurveyed(go.transform))
            .Select(go => new PartSighting { Name = go.name, X = go.transform.position.x, Y = go.transform.position.y })
            .ToList();
        foreach (DictionaryEntry entry in entities)
        {
            GameObject body = HandoverWatch.Running(entry.Value, out _);
            if (body != null && body.activeInHierarchy && _kinds.Matches(body.name)) _survey.ActiveEntities.Add((ushort)entry.Key);
        }

        SurveyFile.Write(_path, _survey);
        if (_reference != null && host) SurveyFile.Write(_reference, _survey);
    }

    /// <summary>
    /// A part of a surveyed enemy is inside its body or was taken out of it into the room's root; the same names
    /// inside other enemies, such as another kind's attack range, move with them and are left out.
    /// </summary>
    private bool BelongsToSurveyed(Transform part)
    {
        if (part.parent == null) return true;
        for (Transform parent = part.parent; parent != null; parent = parent.parent)
        {
            if (_kinds.Matches(parent.name)) return true;
        }
        return false;
    }
}

/// <summary>
/// Compares this copy's survey with the other copy's and, when given, with the control: one active object per
/// entity, the same bodies, scales, loose parts and number of enemies on both copies, the entities and parts the
/// control had on the scene host, and the states required of the kind.
/// </summary>
public sealed class CompareEnemiesStep : IStep
{
    private readonly string _mine, _theirs, _reference;
    private readonly string[] _parts, _logicParts, _require;
    private readonly float _tolerance;

    /// <param name="parts">Parts drawn on every copy, compared between the copies and with the control.</param>
    /// <param name="logicParts">Parts only the running original uses, such as a range or a point it aims from,
    /// compared with the control on the scene host only.</param>
    public CompareEnemiesStep(string mine, string theirs, string reference, string[] parts, string[] logicParts,
        string[] require, float tolerance)
    {
        _mine = mine;
        _theirs = theirs;
        _reference = reference;
        _parts = parts;
        _logicParts = logicParts;
        _require = require;
        _tolerance = tolerance;
    }

    public string Description => "compare the enemies with the other copy" + (_reference == null ? "" : " and the control");

    public void Start() { }

    public StepResult Poll()
    {
        if (!File.Exists(_mine) || !File.Exists(_theirs)) return StepResult.Waiting("waiting for both surveys");
        if (_reference != null && !File.Exists(_reference)) return StepResult.Failed($"no control at {_reference}; run the control case first");

        EnemySurvey mine = SurveyFile.Read(_mine), theirs = SurveyFile.Read(_theirs);
        var findings = new List<string>();
        findings.AddRange(SurveyJudge.Copies(mine, "here"));
        findings.AddRange(SurveyJudge.Copies(theirs, "other copy"));
        findings.AddRange(SurveyJudge.Bodies(mine, theirs, _tolerance));
        findings.AddRange(SurveyJudge.Counts(mine, theirs, "on the other copy"));
        findings.AddRange(PartMatcher.Differences(mine.Parts, theirs.Parts, _parts, _tolerance, "on the other copy"));
        findings.AddRange(SurveyJudge.Required(_require, new[] { mine, theirs }));

        if (_reference != null)
        {
            EnemySurvey reference = SurveyFile.Read(_reference);
            findings.AddRange(SurveyJudge.Counts(mine, reference, "in the control"));
            EnemySurvey host = mine.Host ? mine : theirs.Host ? theirs : null;
            if (host == null) findings.Add("neither copy was the scene host at the end");
            else
            {
                findings.AddRange(SurveyJudge.ActiveEntities(host, reference));
                findings.AddRange(PartMatcher.Differences(host.Parts, reference.Parts, _parts.Concat(_logicParts), _tolerance, "in the control"));
            }
        }

        string seen = string.Join(", ", mine.States.Union(theirs.States).OrderBy(state => state));
        return findings.Count == 0
            ? StepResult.Succeeded($"{mine.VisibleCount} enemies, same on both copies; states {seen}")
            : StepResult.Failed(string.Join("; ", findings) + $"; states {seen}");
    }
}

/// <summary>Reads and writes surveys, replacing the file whole so the other copy never reads half of one.</summary>
internal static class SurveyFile
{
    public static void Write(string path, EnemySurvey survey)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonConvert.SerializeObject(survey));
        if (File.Exists(path)) File.Delete(path);
        File.Move(temporary, path);
    }

    public static EnemySurvey Read(string path) => JsonConvert.DeserializeObject<EnemySurvey>(File.ReadAllText(path));
}
