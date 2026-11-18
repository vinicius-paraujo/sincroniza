using Sincroniza.Client.Diagnostics;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Does what F6 does and checks the result: paused collection keeps no samples and hides the border,
    /// resumed collection samples again and shows it.
    /// </summary>
    public sealed class FlightCollectionStep : IStep
    {
        private readonly bool _collecting;
        private float _changed;

        public FlightCollectionStep(bool collecting) { _collecting = collecting; }

        public string Description => (_collecting ? "resume" : "pause") + " flight collection and check the border";

        public void Start()
        {
            if (FlightRecorder.Current != null) FlightRecorder.Current.Collecting = _collecting;
            _changed = Time.unscaledTime;
        }

        public StepResult Poll()
        {
            var recorder = FlightRecorder.Current;
            if (recorder == null) return StepResult.Failed("no flight recorder");
            if (Time.unscaledTime - _changed < 1f) return StepResult.Waiting("letting a second pass");
            var border = GameObject.Find("Sincroniza Debug Flight Mark/Border");
            var shown = border != null && border.activeInHierarchy;
            if (shown != _collecting) return StepResult.Failed($"border shown {shown}, collecting {_collecting}");
            if (_collecting ? recorder.SampleCount == 0 : recorder.SampleCount != 0)
                return StepResult.Failed($"{recorder.SampleCount} samples while collecting is {_collecting}");
            return StepResult.Succeeded($"collecting {_collecting}, {recorder.SampleCount} samples, border shown {shown}");
        }
    }
}
