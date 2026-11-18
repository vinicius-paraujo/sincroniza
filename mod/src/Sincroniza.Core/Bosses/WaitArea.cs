using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Bosses
{
    /// <summary>The waiting area between a fight's gates: who stands in it counts as waiting.</summary>
    public static class WaitArea
    {
        /// <summary>A knight stands a little below the gates' lowest edge when a gate sits on a step.</summary>
        public const float Floor = 1f;

        public static bool Contains(float left, float right, float bottom, float height, float x, float y, float below = Floor, float raise = 0f, float widenLeft = 0f, float widenRight = 0f) =>
            Inside(left - widenLeft, right + widenRight, bottom + raise, height, x, y, below);

        /// <summary>How far each side of a single standing gate the area begins, before the editor widens it.</summary>
        public const float SingleGateHalfWidth = 4f;

        /// <summary>
        /// Whether a gate is one of those listed. A name alone matches a gate of that name in the room or its boss
        /// part; "scene/name" matches only the one in that scene, for rooms that hold another gate of the same name
        /// elsewhere, such as a grub's.
        /// </summary>
        public static bool Names(IEnumerable<string> listed, string scene, string name) =>
            listed.Any(entry => entry == name || entry == scene + "/" + name);

        /// <summary>
        /// The starting left, right and base of an arena shut by one gate and its walls. A standing gate is only one
        /// end of the arena, so the area begins as a span around it for the editor to move and widen. A lid over
        /// the arena spans it, but the knights wait on the floor beneath, which is where the base belongs.
        /// </summary>
        public static (float Left, float Right, float Bottom) SingleGate(float xMin, float xMax, float yMin, float yMax, float? floorBelow)
        {
            if (xMax - xMin <= yMax - yMin)
            {
                var middle = (xMin + xMax) / 2f;
                return (middle - SingleGateHalfWidth, middle + SingleGateHalfWidth, yMin);
            }
            return (xMin, xMax, floorBelow ?? yMin);
        }

        private static bool Inside(float left, float right, float bottom, float height, float x, float y, float below) =>
            left < right && x > left && x < right && y > bottom - below && (height < 0f || y < bottom + height);
    }
}
