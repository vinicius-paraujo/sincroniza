using System;
using System.Collections.Generic;

namespace Sincroniza.Debug.Core.Handover
{
    /// <summary>
    /// How long each kind of lack of progress is tolerated before it counts as a finding.
    /// </summary>
    public sealed class LivenessLimits
    {
        /// <summary>A machine taken over must leave the state it resumed in within this time (L1).</summary>
        public double ResumeSeconds { get; set; } = 6;

        /// <summary>An enemy may stay alive without health for this long (L2).</summary>
        public double ZeroHealthSeconds { get; set; } = 2;

        /// <summary>A damaging object spawned during the fight may stay still for this long (L3).</summary>
        public double StillHazardSeconds { get; set; } = 3;

        /// <summary>The fight must end this long after its last boss died (L4).</summary>
        public double EndSeconds { get; set; } = 10;

        /// <summary>A body may fall with no collider for this long (L6).</summary>
        public double FallingSeconds { get; set; } = 1;

        /// <summary>States that wait for something outside the machine, such as a sleeping boss.</summary>
        public ISet<string> WaitStates { get; } = new HashSet<string>(StringComparer.Ordinal) { "Sleep", "Dormant", "Idle", "Rest" };
    }

    /// <summary>One broken invariant: its code, the body or object, when, and what was seen.</summary>
    public sealed class Finding
    {
        public Finding(string code, string key, double time, string detail)
        {
            Code = code; Key = key; Time = time; Detail = detail;
        }

        public string Code { get; }
        public string Key { get; }
        public double Time { get; }
        public string Detail { get; }

        public override string ToString() => $"{Code} {Key} at {Time:0.00}: {Detail}";
    }

    /// <summary>What a copy sees of one body it runs, in one frame.</summary>
    public sealed class BodySample
    {
        public string Entity { get; set; }
        public bool HasHealth { get; set; }
        public int Health { get; set; }
        public bool Dead { get; set; }
        public bool Shown { get; set; }

        /// <summary>Moved by gravity with no solid collider, so nothing holds it on the floor.</summary>
        public bool Falling { get; set; }

        public bool OutOfRoom { get; set; }

        /// <summary>Active state of each machine of the body, by machine name.</summary>
        public IDictionary<string, string> States { get; set; } = new Dictionary<string, string>();
    }

    /// <summary>A state a machine left, with how long it was held, for calibrating the limits.</summary>
    public sealed class StateDwell
    {
        public StateDwell(string entity, string machine, string state, double seconds, bool resumed)
        {
            Entity = entity; Machine = machine; State = state; Seconds = seconds; Resumed = resumed;
        }

        public string Entity { get; }
        public string Machine { get; }
        public string State { get; }
        public double Seconds { get; }

        /// <summary>Whether the state was the one the machine resumed in after a change of scene host.</summary>
        public bool Resumed { get; }
    }

    /// <summary>
    /// Judges, frame by frame, what each change of scene host does to the bodies this copy then runs, and reports each
    /// broken rule once per change. It knows nothing of Unity: the game side samples the bodies and passes plain
    /// values. Whether a boss keeps making progress across changes is judged by <see cref="ProgressTracker"/>, since
    /// one copy alone runs the room only between two changes.
    /// </summary>
    public sealed class LivenessMonitor
    {
        private readonly LivenessLimits _limits;
        private readonly Dictionary<string, Machine> _machines = new Dictionary<string, Machine>();
        private readonly Dictionary<string, double> _zeroHealthSince = new Dictionary<string, double>();
        private readonly Dictionary<string, double> _fallingSince = new Dictionary<string, double>();
        private readonly Dictionary<string, Hazard> _hazards = new Dictionary<string, Hazard>();
        private readonly HashSet<string> _reported = new HashSet<string>();
        private bool _running;
        private double? _tookAt;
        private double? _bossDiedAt;
        private bool _fightActive;
        private int _episode;

        public LivenessMonitor(LivenessLimits limits = null)
        {
            _limits = limits ?? new LivenessLimits();
        }

        public List<Finding> Findings { get; } = new List<Finding>();
        public List<StateDwell> Dwells { get; } = new List<StateDwell>();

        /// <summary>This copy became the scene host: the next state of each machine is the one it resumed in.</summary>
        public void TookRole(double time)
        {
            _episode++;
            _running = true;
            _tookAt = time;
            _machines.Clear();
            _zeroHealthSince.Clear();
            _fallingSince.Clear();
        }

        /// <summary>This copy runs the room from its start, so nothing was resumed.</summary>
        public void RunsFromStart()
        {
            _episode++;
            _running = true;
            _tookAt = null;
        }

        /// <summary>Another copy runs the room now; what this copy shows is not judged.</summary>
        public void LostRole()
        {
            _running = false;
            _tookAt = null;
            _machines.Clear();
            _zeroHealthSince.Clear();
            _fallingSince.Clear();
        }

        public void FightActive(bool active, double time)
        {
            if (_fightActive && !active) _bossDiedAt = null;
            _fightActive = active;
        }

        public void BossDied(double time)
        {
            if (_bossDiedAt == null) _bossDiedAt = time;
        }

        public IList<Finding> Observe(double time, BodySample body)
        {
            var found = new List<Finding>();
            if (!_running || body == null) return found;
            foreach (var pair in body.States) ObserveMachine(time, body, pair.Key, pair.Value, found);
            if (body.HasHealth && !body.Dead && body.Shown && body.Health <= 0)
            {
                if (!_zeroHealthSince.TryGetValue(body.Entity, out var since)) _zeroHealthSince[body.Entity] = since = time;
                if (time - since > _limits.ZeroHealthSeconds)
                {
                    Report(found, "L2", body.Entity, time, $"alive with {body.Health} health for {time - since:0.0} s");
                }
            }
            else
            {
                _zeroHealthSince.Remove(body.Entity);
            }

            var alive = !body.HasHealth || !body.Dead;
            if (alive && body.Shown && body.OutOfRoom) Report(found, "L6", body.Entity + " out", time, "outside the room");
            if (alive && body.Shown && body.Falling)
            {
                if (!_fallingSince.TryGetValue(body.Entity, out var since)) _fallingSince[body.Entity] = since = time;
                if (time - since > _limits.FallingSeconds)
                {
                    Report(found, "L6", body.Entity + " falling", time, $"dynamic with no solid collider for {time - since:0.0} s");
                }
            }
            else
            {
                _fallingSince.Remove(body.Entity);
            }

            Findings.AddRange(found);
            return found;
        }

        /// <summary>
        /// A damaging object that is not an entity. Objects already in the room before the fight, such as thorns,
        /// are part of the room and never judged.
        /// </summary>
        public IList<Finding> ObserveHazard(double time, string key, bool partOfRoom, float x, float y)
        {
            var found = new List<Finding>();
            if (partOfRoom) return found;
            if (!_hazards.TryGetValue(key, out var hazard) || Math.Abs(hazard.X - x) > 0.05f || Math.Abs(hazard.Y - y) > 0.05f)
            {
                _hazards[key] = new Hazard { X = x, Y = y, StillSince = time };
                return found;
            }

            if (time - hazard.StillSince > _limits.StillHazardSeconds)
            {
                Report(found, "L3", key, time, $"still at {x:0.0},{y:0.0} for {time - hazard.StillSince:0.0} s");
            }

            Findings.AddRange(found);
            return found;
        }

        /// <summary>An object that is gone stops being judged, so a pooled body reused later starts afresh.</summary>
        public void HazardGone(string key) => _hazards.Remove(key);

        /// <summary>Rules that depend on time alone, checked once per frame.</summary>
        public IList<Finding> Tick(double time)
        {
            var found = new List<Finding>();
            if (_bossDiedAt.HasValue && _fightActive && time - _bossDiedAt.Value > _limits.EndSeconds)
            {
                Report(found, "L4", "fight", time, $"still on {time - _bossDiedAt.Value:0.0} s after the last boss died");
            }

            Findings.AddRange(found);
            return found;
        }

        private void ObserveMachine(double time, BodySample body, string machine, string state, List<Finding> found)
        {
            var key = body.Entity + "/" + machine;
            if (!_machines.TryGetValue(key, out var entry))
            {
                // The first state seen after a change of scene host is the one the machine resumed in.
                _machines[key] = new Machine { State = state, Since = time, Resumed = _tookAt.HasValue };
                return;
            }

            if (entry.State != state)
            {
                Dwells.Add(new StateDwell(body.Entity, machine, entry.State, time - entry.Since, entry.Resumed));
                _machines[key] = new Machine { State = state, Since = time };
                return;
            }

            var held = time - entry.Since;
            var waits = _limits.WaitStates.Contains(state);
            var alive = !body.HasHealth || !body.Dead;
            if (entry.Resumed && !waits && alive && held > _limits.ResumeSeconds)
            {
                Report(found, "L1", key + "/" + state, time, $"resumed in {state} and still there after {held:0.0} s");
            }
        }

        // Each change of scene host is judged on its own, so the same failure after a later change counts again.
        private void Report(List<Finding> found, string code, string key, double time, string detail)
        {
            if (_reported.Add(code + "|" + key + "|" + _episode)) found.Add(new Finding(code, key, time, detail));
        }

        private sealed class Machine
        {
            public string State;
            public double Since;
            public bool Resumed;
        }

        private sealed class Hazard
        {
            public float X, Y;
            public double StillSince;
        }
    }
}
