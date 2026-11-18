using System.Collections.Generic;

namespace Sincroniza.Core.Bosses.Targeting
{
    public static class NearestTarget
    {
        public static int? Choose(double x, double y, IEnumerable<TargetCandidate> players)
        {
            int? nearest = null;
            var nearestDistance = double.PositiveInfinity;

            foreach (var player in players)
            {
                if (!player.Alive || !player.Present || player.Spectating) continue;

                var dx = player.X - x;
                var dy = player.Y - y;
                var distance = dx * dx + dy * dy;
                if (double.IsNaN(distance) || double.IsInfinity(distance)) continue;

                // Only the scene host chooses; a stable tie avoids depending on collection order.
                if (distance < nearestDistance || (distance == nearestDistance && (!nearest.HasValue || player.Id < nearest)))
                {
                    nearest = player.Id;
                    nearestDistance = distance;
                }
            }

            return nearest;
        }
    }
}
