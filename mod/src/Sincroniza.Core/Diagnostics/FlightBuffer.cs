using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Diagnostics
{
    /// <summary>A bounded history; timestamps also expire samples when the game pauses or changes rooms.</summary>
    public sealed class FlightBuffer
    {
        private readonly Queue<(double Time, string Data)> _samples = new Queue<(double, string)>();
        private readonly int _capacity, _maxCharacters;
        private readonly double _seconds;
        private int _characters;
        public FlightBuffer(int capacity, double seconds = 60, int maxCharacters = 8 * 1024 * 1024)
        {
            if (capacity <= 0 || seconds <= 0 || !Finite(seconds) || maxCharacters <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));
            _capacity = capacity; _seconds = seconds; _maxCharacters = maxCharacters;
        }
        public int Count => _samples.Count;
        public int Characters => _characters;
        public int Dropped { get; private set; }
        public void Add(string sample) => Add(sample, 0);
        public void Add(string sample, double now)
        {
            if (sample == null || !Finite(now)) throw new ArgumentException("Invalid sample.");
            Trim(now);
            if (sample.Length > _maxCharacters) { Dropped++; return; }
            while (_samples.Count >= _capacity || _characters + sample.Length > _maxCharacters) Remove();
            _samples.Enqueue((now, sample)); _characters += sample.Length;
        }
        public IReadOnlyList<string> Snapshot() => _samples.Select(s => s.Data).ToArray();
        public IReadOnlyList<string> Snapshot(double now) { Trim(now); return Snapshot(); }
        public void Clear() { _samples.Clear(); _characters = 0; Dropped = 0; }
        private void Trim(double now) { while (_samples.Count > 0 && now - _samples.Peek().Time > _seconds) Remove(); }
        private void Remove() { _characters -= _samples.Dequeue().Data.Length; Dropped++; }
        public static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
