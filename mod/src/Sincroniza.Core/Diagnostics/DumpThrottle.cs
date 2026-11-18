using System;
using System.Collections.Generic;

namespace Sincroniza.Core.Diagnostics
{
    /// <summary>Bounds both repeated writes and the number of remembered reasons.</summary>
    public sealed class DumpThrottle
    {
        private readonly double _intervalSeconds;
        private readonly Dictionary<string, double> _last = new Dictionary<string, double>();
        public DumpThrottle(double intervalSeconds)
        {
            if (!FlightBuffer.Finite(intervalSeconds) || intervalSeconds <= 0) throw new ArgumentOutOfRangeException(nameof(intervalSeconds));
            _intervalSeconds = intervalSeconds;
        }
        public bool Allow(string reason, double now)
        {
            if (string.IsNullOrEmpty(reason) || !FlightBuffer.Finite(now)) return false;
            if (_last.TryGetValue(reason, out var last) && now - last < _intervalSeconds) return false;
            // Callers use fixed categories. Unknown categories cannot grow memory indefinitely.
            if (!_last.ContainsKey(reason) && _last.Count >= 32) return false;
            _last[reason] = now;
            return true;
        }
        public void Clear() => _last.Clear();
    }
}
