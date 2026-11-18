using System.Collections.Generic;
using System.Linq;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Plays several ability courses on the stage, one after another, each from the same place, and reports every
    /// one of them, so a single failure does not hide how the others went. Courses are written "name=script",
    /// separated by '|'.
    /// </summary>
    public sealed class AbilityBatteryStep : IStep
    {
        private readonly Queue<KeyValuePair<string, string>> _courses;
        private readonly List<string> _results = new List<string>();
        private readonly float _x, _y;
        private readonly string _folder;
        private IStep _current;
        private string _name;
        private int _failed;

        public AbilityBatteryStep(string folder, string courses, float x, float y)
        {
            _folder = folder;
            _x = x;
            _y = y;
            _courses = new Queue<KeyValuePair<string, string>>(courses.Split('|').Select(entry => entry.Trim()).Where(entry => entry.Length > 0)
                .Select(entry =>
                {
                    var split = entry.IndexOf('=');
                    return new KeyValuePair<string, string>(entry.Substring(0, split).Trim(), entry.Substring(split + 1).Trim());
                }));
        }

        public string Description => $"play {_courses.Count} ability courses and replay each";
        public void Start() { }

        public StepResult Poll()
        {
            if (_current == null)
            {
                if (_courses.Count == 0)
                {
                    var report = string.Join(" || ", _results.ToArray());
                    return _failed == 0 ? StepResult.Succeeded(report) : StepResult.Failed($"{_failed} of {_results.Count} failed: {report}");
                }
                var next = _courses.Dequeue();
                _name = next.Key;
                _current = new Sequence(new PlaceKnightStep(_x, _y), new AbilityCourseStep(_folder, next.Key, next.Value));
                _current.Start();
            }
            var result = _current.Poll();
            if (result.State == StepState.Running) return StepResult.Waiting($"{_name}: {result.Message}");
            var passed = result.State == StepState.Succeeded;
            if (!passed) _failed++;
            _results.Add($"{(passed ? "PASS" : "FAIL")} {_name}: {result.Message}");
            _current = null;
            return StepResult.Waiting($"{_name} {(passed ? "passed" : "failed")}");
        }

        // Two steps run as one: the second begins once the first succeeded.
        private sealed class Sequence : IStep
        {
            private readonly IStep _first, _second;
            private bool _onSecond;

            public Sequence(IStep first, IStep second)
            {
                _first = first;
                _second = second;
            }

            public string Description => _second.Description;
            public void Start() => _first.Start();

            public StepResult Poll()
            {
                if (!_onSecond)
                {
                    var placed = _first.Poll();
                    if (placed.State != StepState.Succeeded) return placed;
                    _onSecond = true;
                    _second.Start();
                }
                return _second.Poll();
            }
        }
    }
}
