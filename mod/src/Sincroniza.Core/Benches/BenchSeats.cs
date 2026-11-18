using System;
using System.Collections.Generic;

namespace Sincroniza.Core.Benches
{
    // Seats are numbered from the centre: 0 is the game's own seat, 1 and -1 are next to it, and so on.
    public static class BenchSeats
    {
        // Close enough for three knights on the game's smallest benches, as approved in the prototype.
        public const float Spacing = 0.85f;
        public const int MaxCount = 7;

        // Room for the knight's own width at the outer seats.
        private const float EdgeMargin = 0.15f;

        public static int Count(float benchWidth)
        {
            var perSide = (int)Math.Floor((benchWidth / 2f - EdgeMargin) / Spacing);
            return Math.Max(1, Math.Min(MaxCount, 1 + 2 * Math.Max(0, perSide)));
        }

        public static float Offset(int seat) => seat * Spacing;

        // The centre first, then the nearest free seat on the side the player arrived from, then the other side.
        // With every seat taken the player sits in the centre, as in the game.
        public static int Choose(int count, ICollection<int> taken, int arrivalSide)
        {
            if (!taken.Contains(0)) return 0;

            var side = arrivalSide < 0 ? -1 : 1;
            var perSide = (count - 1) / 2;
            for (var distance = 1; distance <= perSide; distance++)
            {
                if (!taken.Contains(side * distance)) return side * distance;
                if (!taken.Contains(-side * distance)) return -side * distance;
            }

            return 0;
        }
    }
}
