using System.Globalization;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Formats game values for reports, independent of the system's number format.
    /// </summary>
    internal static class Format
    {
        public static string Position(Vector3 position) =>
            string.Format(CultureInfo.InvariantCulture, "({0:0.0}, {1:0.0})", position.x, position.y);
    }
}
