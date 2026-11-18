using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// The visible copy of a room object. HKMP may show a client copy named "(Clone)" and hide the original, so
    /// the active one is what the player sees.
    /// </summary>
    internal static class VisibleObject
    {
        public static readonly Dictionary<string, Vector3> Recorded = new Dictionary<string, Vector3>();

        public static GameObject Find(string name) => Object.FindObjectsOfType<Transform>()
            .Select(transform => transform.gameObject)
            .FirstOrDefault(go => go.activeInHierarchy && (go.name == name || go.name == name + "(Clone)"));
    }

    public sealed class RecordObjectStep : IStep
    {
        private readonly string _name;
        public RecordObjectStep(string name) => _name = name;
        public string Description => $"record the position of {_name}";
        public void Start() { }

        public StepResult Poll()
        {
            var go = VisibleObject.Find(_name);
            if (go == null) return StepResult.Waiting($"{_name} not visible");
            VisibleObject.Recorded[_name] = go.transform.position;
            return StepResult.Succeeded($"{go.name} at {go.transform.position}");
        }
    }

    /// <summary>
    /// Expects one active copy of an entity: the original on the scene host, the network copy on a client. Two
    /// active copies are a former host that kept running its own enemy.
    /// </summary>
    public sealed class ExpectEntityCopyStep : IStep
    {
        private readonly string _name;
        private readonly bool _clone;

        public ExpectEntityCopyStep(string name, bool clone)
        {
            _name = name;
            _clone = clone;
        }

        public string Description => $"expect only the {(_clone ? "network copy" : "original")} of {_name} to be active";
        public void Start() { }

        public StepResult Poll()
        {
            var active = Object.FindObjectsOfType<Transform>().Select(transform => transform.gameObject)
                .Where(go => go.activeInHierarchy && (go.name == _name || go.name == _name + "(Clone)")).ToList();
            var clones = active.Count(go => go.name != _name);
            return active.Count == 1 && clones == (_clone ? 1 : 0)
                ? StepResult.Succeeded($"{active[0].name} is the only active copy{Physics(active[0])}")
                : StepResult.Waiting($"{active.Count} active, {clones} network copies");
        }

        // A stopped enemy can be a disabled behaviour, a frozen body or a position that keeps being overwritten.
        private static string Physics(GameObject go)
        {
            var body = go.GetComponent<Rigidbody2D>();
            var climber = go.GetComponent<Climber>();
            return $"; velocity {body?.velocity}, kinematic {body?.isKinematic}, simulated {body?.simulated}, " +
                $"constraints {body?.constraints}, climber enabled {climber?.enabled}";
        }
    }

    /// <summary>Expects the visible object to have moved at least a distance from where it was recorded and to stay there.</summary>
    public sealed class ExpectObjectMovedStep : IStep
    {
        private readonly string _name;
        private readonly float _distance;
        private float _since = -1;

        public ExpectObjectMovedStep(string name, float distance)
        {
            _name = name;
            _distance = distance;
        }

        public string Description => $"expect {_name} to move at least {_distance}";
        public void Start() { }

        public StepResult Poll()
        {
            var go = VisibleObject.Find(_name);
            if (go == null || !VisibleObject.Recorded.TryGetValue(_name, out var start)) return StepResult.Waiting($"{_name} not visible or not recorded");
            var moved = Vector3.Distance(start, go.transform.position);
            if (moved < _distance)
            {
                _since = -1;
                return StepResult.Waiting($"{go.name} moved {moved:0.0}");
            }

            if (_since < 0) _since = Time.unscaledTime;
            return Time.unscaledTime - _since >= 1f
                ? StepResult.Succeeded($"{go.name} moved {moved:0.0}, from {start} to {go.transform.position}")
                : StepResult.Waiting($"{go.name} moved {moved:0.0}");
        }
    }

    /// <summary>Writes where the visible object is, once it has stopped moving, so another copy can compare.</summary>
    public sealed class ShareObjectStep : IStep
    {
        private readonly string _name;
        private readonly string _path;
        private Vector3 _last;
        private float _still = -1;

        public ShareObjectStep(string name, string path)
        {
            _name = name;
            _path = path;
        }

        public string Description => $"share the resting position of {_name}";
        public void Start() { }

        public StepResult Poll()
        {
            var go = VisibleObject.Find(_name);
            if (go == null) return StepResult.Waiting($"{_name} not visible");
            var position = go.transform.position;
            if (Vector3.Distance(position, _last) > 0.01f)
            {
                _last = position;
                _still = Time.unscaledTime;
                return StepResult.Waiting($"{_name} at {position}");
            }

            if (Time.unscaledTime - _still < 1f) return StepResult.Waiting($"{_name} settling at {position}");
            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            File.WriteAllText(_path, string.Format(CultureInfo.InvariantCulture, "{0} {1}", position.x, position.y));
            return StepResult.Succeeded($"{_name} rests at {position}");
        }
    }

    /// <summary>Expects the visible object to rest where another copy shared it, within a small tolerance.</summary>
    public sealed class ExpectObjectAtSharedStep : IStep
    {
        private const float Tolerance = 0.5f;
        private readonly string _name;
        private readonly string _path;
        private float _since = -1;

        public ExpectObjectAtSharedStep(string name, string path)
        {
            _name = name;
            _path = path;
        }

        public string Description => $"expect {_name} where the other copy has it";
        public void Start() { }

        public StepResult Poll()
        {
            var go = VisibleObject.Find(_name);
            if (go == null || !File.Exists(_path)) return StepResult.Waiting($"{_name} not visible or not shared yet");
            var parts = File.ReadAllText(_path).Split(' ');
            var shared = new Vector2(float.Parse(parts[0], CultureInfo.InvariantCulture), float.Parse(parts[1], CultureInfo.InvariantCulture));
            var gap = Vector2.Distance(shared, go.transform.position);
            if (gap > Tolerance)
            {
                _since = -1;
                return StepResult.Waiting($"{go.name} at {go.transform.position}, other copy at {shared}");
            }

            if (_since < 0) _since = Time.unscaledTime;
            return Time.unscaledTime - _since >= 1f
                ? StepResult.Succeeded($"{go.name} at {go.transform.position}, other copy at {shared}")
                : StepResult.Waiting($"{go.name} at {go.transform.position}");
        }
    }
}
