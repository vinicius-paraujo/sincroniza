using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Benches
{
    // Who sits where, on every bench of the world. A player holds at most one seat at a time.
    public sealed class BenchOccupancy
    {
        private readonly Dictionary<string, Dictionary<int, ushort>> _benches = new Dictionary<string, Dictionary<int, ushort>>();
        private readonly Dictionary<ushort, string> _benchOf = new Dictionary<ushort, string>();

        public int Claim(string bench, ushort player, int seatCount, int arrivalSide)
        {
            Release(player);
            if (!_benches.TryGetValue(bench, out var seats))
            {
                seats = new Dictionary<int, ushort>();
                _benches[bench] = seats;
            }

            var seat = BenchSeats.Choose(seatCount, seats.Keys.ToList(), arrivalSide);
            // On a full bench the centre is shared, so it only records a player when it is free.
            if (!seats.ContainsKey(seat)) seats[seat] = player;
            _benchOf[player] = bench;
            return seat;
        }

        public void Release(ushort player)
        {
            if (!_benchOf.TryGetValue(player, out var bench)) return;
            _benchOf.Remove(player);
            var seats = _benches[bench];
            foreach (var seat in seats.Where(pair => pair.Value == player).Select(pair => pair.Key).ToList())
            {
                seats.Remove(seat);
            }

            if (seats.Count == 0) _benches.Remove(bench);
        }
    }
}
