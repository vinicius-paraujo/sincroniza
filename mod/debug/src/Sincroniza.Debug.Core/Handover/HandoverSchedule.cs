using System;

namespace Sincroniza.Debug.Core.Handover
{
    /// <summary>
    /// When the next forced change of scene host happens. The delays come from a seeded generator, so a run that
    /// found a failure can be repeated with the same instants.
    /// </summary>
    public sealed class HandoverSchedule
    {
        private readonly Random _random;
        private readonly double _min, _max;
        private readonly int _limit;

        public HandoverSchedule(int seed, double minSeconds, double maxSeconds, int limit)
        {
            if (minSeconds <= 0 || maxSeconds < minSeconds) throw new ScenarioException("The handover interval needs 0 < min <= max.");
            if (limit <= 0) throw new ScenarioException("The handover count must be positive.");
            _random = new Random(seed);
            _min = minSeconds;
            _max = maxSeconds;
            _limit = limit;
            Seed = seed;
        }

        public int Seed { get; }
        public int Done { get; private set; }
        public double Next { get; private set; } = double.NaN;
        public bool Finished => Done >= _limit;

        /// <summary>Sets the first instant, counted from the moment the schedule starts.</summary>
        public void Begin(double now) => Next = now + Delay();

        /// <summary>Whether a change is due now. A change that cannot happen, with nobody else in the room, waits.</summary>
        public bool Due(double now) => !Finished && now >= Next;

        public void Happened(double now)
        {
            Done++;
            Next = now + Delay();
        }

        private double Delay() => _min + _random.NextDouble() * (_max - _min);
    }
}
