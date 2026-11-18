using UnityEngine;

namespace Sincroniza.Client.Hero
{
    /// <summary>Looks for terrain right beneath a point.</summary>
    public static class GroundProbe
    {
        private const int TerrainLayer = 8;
        private const float Reach = 2.5f;

        // The knight's grounded flag is only refreshed by physics; after a teleport or in the frame a sensor
        // fires it can still describe the previous position, so the floor itself is checked too.
        public static bool Beneath(Vector2 point) =>
            Physics2D.Raycast(point, Vector2.down, Reach, 1 << TerrainLayer).collider != null;
    }
}
