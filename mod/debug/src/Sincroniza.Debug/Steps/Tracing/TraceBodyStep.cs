using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Writes, every frame for a while, where each running body with a given name is, how it moves and which
    /// state drives it, so a body that leaves its room after a handover shows the frame and state it left in.
    /// </summary>
    public sealed class TraceBodyStep : IStep
    {
        private readonly string _folder, _name, _phase;
        private readonly float _seconds;
        private readonly List<string> _rows = new List<string>();
        private float _since = -1;

        public TraceBodyStep(string folder, string name, float seconds, string phase)
        {
            _folder = folder; _name = name; _seconds = seconds; _phase = phase;
        }

        public string Description => $"trace {_name} for {_seconds} s ({_phase})";
        public void Start() { }

        public StepResult Poll()
        {
            if (_since < 0) _since = Time.unscaledTime;
            foreach (var body in HandoverSnapshotStep.RunningBodies().Where(pair => pair.Value != null && pair.Value.name.StartsWith(_name)))
            {
                var target = body.Value;
                var rigid = target.GetComponent<Rigidbody2D>();
                var collider = target.GetComponent<Collider2D>();
                var states = string.Join(";", target.GetComponents<PlayMakerFSM>().Select(fsm => fsm.FsmName + ":" + fsm.ActiveStateName));
                _rows.Add(string.Format(CultureInfo.InvariantCulture,
                    "{0:0.000}\t{1}\t{2}\t{3:0.00},{4:0.00}\t{5}\t{6}\t{7}\t{8}",
                    Time.unscaledTime - _since, _phase, body.Key, target.transform.position.x, target.transform.position.y,
                    rigid == null ? "-" : string.Format(CultureInfo.InvariantCulture, "v {0:0.0},{1:0.0} g {2} kin {3}", rigid.velocity.x, rigid.velocity.y, rigid.gravityScale, rigid.isKinematic),
                    collider == null ? "-" : $"col {collider.enabled} trig {collider.isTrigger} layer {target.layer}",
                    target.activeInHierarchy ? "on" : "off", states));
            }
            if (Time.unscaledTime - _since < _seconds) return StepResult.Waiting($"{_rows.Count} rows");
            Directory.CreateDirectory(_folder);
            File.AppendAllLines(Path.Combine(_folder, "trace.tsv"), _rows);
            return StepResult.Succeeded($"{_rows.Count} rows");
        }
    }
}
