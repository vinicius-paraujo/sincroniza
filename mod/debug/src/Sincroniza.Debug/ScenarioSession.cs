using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Newtonsoft.Json;
using Sincroniza.Debug.Core;
using Sincroniza.Debug.Steps;
using UnityEngine;

namespace Sincroniza.Debug;

/// <summary>Runs standalone scenarios or accepts new cases in the same game process.</summary>
public sealed class ScenarioSession : MonoBehaviour
{
    public static bool KeepOpen { get; set; }
    /// <summary>True in a game opened to run scenarios, whose save belongs to the scenarios and not to manual choices.</summary>
    public static bool Testing { get; private set; }
    private ScenarioRunner _runner;
    private string _reportPath, _name, _folder, _ticket, _output;
    private int _stepCount, _reported;
    private SessionInbox _inbox;
    private Action<string> _log;
    private float _nextRequest;
    private bool _stopOnManualInput;

    private static ScenarioSession Create(Action<string> log)
    {
        var host = new GameObject("Sincroniza Debug Scenario");
        DontDestroyOnLoad(host);
        ScenarioSession session = host.AddComponent<ScenarioSession>();
        session._log = log;
        CutsceneSkipper.Attach(host);
        Testing = true;
        ConfigureRendering();
        return session;
    }
    private static void ConfigureRendering()
    {
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        QualitySettings.antiAliasing = 0;
        Application.targetFrameRate = 30;
    }
    public static void Start(string scenarioPath, Action<string> log) => Create(log).Load(scenarioPath);
    public static void Listen(string folder, Action<string> log)
    {
        ScenarioSession session = Create(log);
        session._folder = Path.GetFullPath(folder);
        session._inbox = new SessionInbox(session._folder, Process.GetCurrentProcess().StartTime.ToUniversalTime());
        session.Status("READY");
        log("Reusable test session ready at " + session._folder);
    }
    private void Load(string scenarioPath)
    {
        KeepOpen = false;
        _reported = 0;
        _name = Path.GetFileNameWithoutExtension(scenarioPath);
        _output = _folder == null ? Path.Combine(Path.GetDirectoryName(scenarioPath), _name + ".output")
            : Path.Combine(Path.GetDirectoryName(_folder), "runs", _ticket + "-" + Path.GetFileName(_folder));
        Directory.CreateDirectory(_output);
        _reportPath = _folder == null ? Path.ChangeExtension(scenarioPath, ".report.txt") : Path.Combine(_output, "report.txt");
        try
        {
            ScenarioSpec spec = JsonConvert.DeserializeObject<ScenarioSpec>(File.ReadAllText(scenarioPath));
            _stopOnManualInput = spec.StopOnManualInput;
            // Background helpers of the previous case end with it; a reason to stop that case must not stop this one.
            Steps.HandoverWatch.Stop();
            Steps.HandoverChaos.Stop();
            Steps.KeepInvincibleStep.StopAll();
            Steps.RegressionDialogueStep.StopAll();
            Steps.RegressionHandoverStep.StopAll();
            IReadOnlyList<ScheduledStep> steps = GameSteps.Catalog(Clock, _output).Build(spec);
            _stepCount = steps.Count;
            _runner = new ScenarioRunner(steps, Clock, new HeroGuard(spec.AllowInvincible).Violation, () => Steps.HandoverWatch.AbortReason);
            _log($"Running scenario {_name} with {_stepCount} steps.");
            Status("RUNNING");
        }
        catch (Exception error) when (error is IOException || error is JsonException || error is ScenarioException)
        {
            File.WriteAllText(_reportPath, $"Scenario: {_name}{Environment.NewLine}Result: INVALID{Environment.NewLine}{error.Message}");
            Status("INVALID", error.Message);
            if (_folder == null) Application.Quit();
        }
    }
    private static double Clock() => Time.realtimeSinceStartup;
    private void PollRequest()
    {
        if (_inbox == null || Time.realtimeSinceStartup < _nextRequest) return;
        _nextRequest = Time.realtimeSinceStartup + 0.2f;
        try
        {
            if (!_inbox.TryTake(out SessionRequest request)) return;
            if (request.Cancel)
            {
                if (_runner != null) _runner.Cancel("Cancelled by the card runner after a peer failure or timeout.");
                else { _ticket = request.Ticket; Status("CANCELLED"); }
            }
            else if (_runner == null)
            {
                _ticket = request.Ticket;
                Load(request.Scenario);
            }
            else
            {
                _log("Ignored a new case while another request is running: " + request.Ticket);
            }
        }
        catch (ScenarioException error) { _log("Invalid session request: " + error.Message); }
    }
    private void Status(string state, string error = null)
    {
        if (_folder == null) return;
        var process = Process.GetCurrentProcess();
        var status = new
        {
            Ticket = _ticket,
            State = state,
            ProcessId = process.Id,
            StartedUtc = process.StartTime.ToUniversalTime(),
            UpdatedUtc = DateTime.UtcNow,
            Scenario = _name,
            Report = _reportPath,
            Output = _output,
            Error = error,
            Width = Screen.width,
            Height = Screen.height,
            FrameRate = Application.targetFrameRate,
        };
        string path = Path.Combine(_folder, "status.json");
        string temp = path + ".tmp";
        File.WriteAllText(temp, JsonConvert.SerializeObject(status, Formatting.Indented));
        if (File.Exists(path)) File.Delete(path);
        File.Move(temp, path);
    }
    // Unity calls this only for a quit asked of the game itself (its window closed, Alt+F4, the menu); a crash or a
    // process killed from outside never reaches it, so the card runner tells them apart by this file.
    private void OnApplicationQuit()
    {
        if (_folder == null) return;
        var exit = new
        {
            Cause = "CLOSED",
            Ticket = _ticket,
            Scenario = _name,
            Running = _runner != null,
            StepsRun = _runner?.Records.Count ?? 0,
            StepCount = _stepCount,
            ClosedUtc = DateTime.UtcNow,
        };
        File.WriteAllText(Path.Combine(_folder, "exit.json"), JsonConvert.SerializeObject(exit, Formatting.Indented));
    }
    // Action results and anything short of success keep a picture of what the game showed at that moment.
    private void Capture(StepRecord record, int index)
    {
        if (record.Phase != StepPhase.Act && record.Result.State == StepState.Succeeded) return;
        ScreenCapture.CaptureScreenshot(Path.Combine(_output, $"step-{index:00}-{record.Result.State}.png"));
    }
    private static void RestoreInput()
    {
        foreach (BenchSeatTrace trace in UnityEngine.Object.FindObjectsOfType<BenchSeatTrace>())
        {
            trace.ReleaseInput();
            UnityEngine.Object.Destroy(trace.gameObject);
        }
        if (InputHandler.Instance?.inputActions != null) InputHandler.Instance.inputActions.Enabled = true;
    }
    private void Update()
    {
        ConfigureRendering();
        PollRequest();
        if (_runner == null) return;
        HeroActions actions = InputHandler.Instance?.inputActions;
        if (_stopOnManualInput && actions != null && (actions.up.WasPressed || actions.down.WasPressed))
            _runner.Cancel("Manual input detected; the scenario yielded control without changing the player's action.");
        _runner.Tick();
        if (_runner.Records.Count != _reported)
        {
            _reported = _runner.Records.Count;
            Capture(_runner.Records[_reported - 1], _reported);
            File.WriteAllLines(Path.ChangeExtension(_reportPath, ".progress.txt"), ReportFormatter.Format(_name, _runner, _stepCount));
        }
        if (!_runner.IsFinished) return;
        File.WriteAllLines(_reportPath, ReportFormatter.Format(_name, _runner, _stepCount));
        string result = _runner.Cancelled ? "CANCELLED" : _runner.Failed ? "FAILED" : _runner.Inconclusive ? "INCONCLUSIVE" : "PASSED";
        _runner = null;
        RestoreInput();
        Status(result);
        if (_folder == null && !KeepOpen) Application.Quit();
    }
}
