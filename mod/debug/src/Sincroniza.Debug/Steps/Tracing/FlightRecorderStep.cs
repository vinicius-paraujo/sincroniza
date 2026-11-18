using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Sincroniza.Client.Diagnostics;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>Uses the same recorder entry point as F8 and verifies the files written by the production client.</summary>
    public sealed class FlightRecorderStep : IStep
    {
        private readonly string _kind, _output, _reason;
        private readonly int _peers;
        private string _before;
        private float _start;
        private static string _session;
        public FlightRecorderStep(string kind, int peers, string output, string reason = null) { _kind = kind; _peers = peers; _output = output; _reason = reason ?? (kind == "exception" ? "Exception" : "Mark"); }
        public string Description => "flight recorder " + _kind;
        public void Start()
        {
            _start = Time.realtimeSinceStartup; _before = FlightRecorder.Current?.LastCapture;
            if (_kind == "mark") FlightRecorder.Current?.MarkProblem();
            if (_kind == "exception") UnityEngine.Debug.LogException(new InvalidOperationException("SIN-083 controlled recorder probe"));
            if (_kind == "remember") _session = FlightRecorder.Current?.Session;
        }
        public StepResult Poll()
        {
            var recorder = FlightRecorder.Current;
            if (recorder == null) return StepResult.Failed("Recorder was not attached.");
            if (_kind == "remember") return StepResult.Succeeded("session recorded");
            if (_kind == "ready") return recorder.ClockReady && recorder.SampleCount >= 10
                ? StepResult.Succeeded("clock synchronized; samples=" + recorder.SampleCount) : StepResult.Waiting("clock/history");
            if (_kind == "newSession") return recorder.ClockReady && recorder.Session != _session
                ? StepResult.Succeeded("new session identity") : StepResult.Waiting("new session");
            if (_kind == "quiet")
            {
                if (recorder.LastCapture != _before) return StepResult.Failed("A capture reached a player in another room.");
                return Time.realtimeSinceStartup - _start >= 6 ? StepResult.Succeeded("other-room client was not captured") : StepResult.Waiting("observing room isolation");
            }
            var path = recorder.LastCapture;
            if (path == null || (_kind != "expect" && path == _before) || !File.Exists(path)) return StepResult.Waiting("capture file");
            var rows = File.ReadAllLines(path).Select(JObject.Parse).ToArray();
            var header = rows[0];
            if (((JArray)header["peers"]).Count != _peers) return StepResult.Waiting("coordinated capture for expected peers");
            if (header.Value<string>("reason") != _reason) return StepResult.Waiting("capture reason " + _reason);
            var frames = rows.Skip(1).ToArray();
            if (frames.Length < 2 || frames.Length > 301) return StepResult.Failed("Invalid frame count.");
            if (frames.Last().Value<double>("localTime") - frames.First().Value<double>("localTime") > 60.01)
                return StepResult.Failed("History exceeded 60 seconds.");
            if (!frames.Any(f => f.Value<bool>("adapterAvailable") && f.Value<int>("entityCount") > 0))
                return StepResult.Failed("No real HKMP entities were recorded.");
            if (!header.Value<bool>("clockReady")) return StepResult.Failed("Capture has no server clock.");
            if (_peers == 1 && !frames.Last().Value<bool>("isHost")) return StepResult.Failed("Remaining player did not become scene host.");
            Directory.CreateDirectory(_output);
            File.Copy(path, Path.Combine(_output, Path.GetFileName(path)), true);
            return StepResult.Succeeded($"incident={header["incident"]}, session={header["session"]}, player={header["player"]}, frames={frames.Length}, reason={header["reason"]}");
        }
    }
}
