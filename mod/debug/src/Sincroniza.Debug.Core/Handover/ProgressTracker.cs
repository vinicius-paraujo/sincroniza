using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Debug.Core.Handover
{
    /// <summary>What a copy knows of a boss in one frame, whoever runs it.</summary>
    /// <remarks>
    /// The copy that runs the room reads the original; any other copy reads the state HKMP keeps for a handover and
    /// the replica, which follows the host. Either way the values describe the fight, not this copy's role in it.
    /// </remarks>
    public sealed class BossPulse
    {
        public string Entity { get; set; }
        public string State { get; set; }
        public int Health { get; set; }
        public bool Dead { get; set; }
        public float X { get; set; }
        public float Y { get; set; }

        /// <summary>Shown, with a collider the nail can reach and not invincible: a player could hit it.</summary>
        public bool Reachable { get; set; }
    }

    /// <summary>How a boss has fared so far, reported even when no limit was crossed.</summary>
    public sealed class BossRecord
    {
        public string State { get; internal set; }
        public double StateSince { get; internal set; }
        public double LastProgress { get; internal set; }
        public double? UnreachableSince { get; internal set; }
        public double LongestWithoutProgress { get; internal set; }
        public string LongestWithoutProgressState { get; internal set; }
        public double LongestUnreachable { get; internal set; }
        public int FirstHealth { get; internal set; } = int.MinValue;
        public int Health { get; internal set; }
        public bool Dead { get; internal set; }
        internal float X, Y;
    }

    /// <summary>
    /// Judges whether each boss keeps making progress during the fight, across changes of scene host. Progress is
    /// what moves a fight towards its end: a new state, lost health or movement. A change of host is not progress,
    /// so a boss stuck in one state stays stuck however often the room changes hands.
    /// </summary>
    public sealed class ProgressTracker
    {
        private readonly double _noProgressSeconds, _unreachableSeconds;
        private readonly float _moveEpsilon;
        private readonly HashSet<string> _reported = new HashSet<string>();
        private bool _fightActive;

        // A burrowing boss stays invincible through a whole dive; healthy fights reached 16 s out of reach, while every
        // fight that stuck for good stayed so for minutes.
        public ProgressTracker(double noProgressSeconds = 10, double unreachableSeconds = 30, float moveEpsilon = 0.3f)
        {
            _noProgressSeconds = noProgressSeconds;
            _unreachableSeconds = unreachableSeconds;
            _moveEpsilon = moveEpsilon;
        }

        public Dictionary<string, BossRecord> Bosses { get; } = new Dictionary<string, BossRecord>();

        public void FightActive(bool active, double time)
        {
            if (active == _fightActive) return;
            _fightActive = active;
            // Time before the fight, such as a boss asleep while players gather, is not judged.
            foreach (var record in Bosses.Values)
            {
                record.LastProgress = time;
                record.UnreachableSince = null;
            }
        }

        public IList<Finding> Observe(double time, BossPulse pulse)
        {
            var found = new List<Finding>();
            if (!Bosses.TryGetValue(pulse.Entity, out var record))
            {
                Bosses[pulse.Entity] = new BossRecord
                {
                    State = pulse.State,
                    StateSince = time,
                    LastProgress = time,
                    FirstHealth = pulse.Health,
                    Health = pulse.Health,
                    Dead = pulse.Dead,
                    X = pulse.X,
                    Y = pulse.Y,
                    UnreachableSince = _fightActive && !pulse.Dead && !pulse.Reachable ? time : (double?)null,
                };
                return found;
            }

            // Movement counts from where the boss last made progress, so a slow drift adds up.
            var moved = Math.Abs(pulse.X - record.X) > _moveEpsilon || Math.Abs(pulse.Y - record.Y) > _moveEpsilon;
            var progressed = pulse.State != record.State || pulse.Health != record.Health || moved;
            if (pulse.State != record.State)
            {
                record.State = pulse.State;
                record.StateSince = time;
            }
            record.Health = pulse.Health;
            record.Dead = pulse.Dead;
            if (progressed || pulse.Dead || !_fightActive)
            {
                record.LastProgress = time;
                record.X = pulse.X;
                record.Y = pulse.Y;
            }

            var without = time - record.LastProgress;
            if (without > record.LongestWithoutProgress)
            {
                record.LongestWithoutProgress = without;
                record.LongestWithoutProgressState = record.State;
            }
            if (without > _noProgressSeconds)
            {
                Report(found, "NOPROGRESS", pulse.Entity, record.LastProgress, time,
                    FormattableString.Invariant($"no new state, health or movement for {without:0.0} s, in {record.State} with {record.Health} health"));
            }

            if (_fightActive && !pulse.Dead && !pulse.Reachable)
            {
                if (record.UnreachableSince == null) record.UnreachableSince = time;
                var unreachable = time - record.UnreachableSince.Value;
                record.LongestUnreachable = Math.Max(record.LongestUnreachable, unreachable);
                if (unreachable > _unreachableSeconds)
                {
                    Report(found, "UNREACHABLE", pulse.Entity, record.UnreachableSince.Value, time,
                        FormattableString.Invariant($"hidden, without a body or invincible for {unreachable:0.0} s, in {record.State}"));
                }
            }
            else
            {
                record.UnreachableSince = null;
            }

            return found;
        }

        /// <summary>One line per boss with the worst it went through, for the case's verdict.</summary>
        public IEnumerable<string> Summary() => Bosses.Select(pair =>
        {
            var r = pair.Value;
            return FormattableString.Invariant($"{pair.Key}: health {r.FirstHealth}->{r.Health}{(r.Dead ? " dead" : "")}, longest without progress ") +
                   FormattableString.Invariant($"{r.LongestWithoutProgress:0.0} s ({r.LongestWithoutProgressState}), longest unreachable {r.LongestUnreachable:0.0} s");
        });

        // One report per stuck spell: progress, or reach, starts a new one.
        private void Report(List<Finding> found, string code, string entity, double since, double time, string detail)
        {
            var key = code + "|" + entity + "|" + since.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
            if (_reported.Add(key)) found.Add(new Finding(code, entity, time, detail));
        }
    }
}
