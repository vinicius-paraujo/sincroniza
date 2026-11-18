using System;

namespace Sincroniza.Core.Difficulty
{
    /// <summary>
    /// Divides the damage one entity receives by a difficulty factor that grows with the number of players. The fractions that do not make a
    /// whole point are carried to the next hit, so the total over a fight is the full damage divided by the factor.
    /// </summary>
    public sealed class DamageShare
    {
        // Guards against a carry such as 0.9999999 being floored to 0.
        private const double Tolerance = 1e-9;

        private double _carry;

        /// <param name="damage">The damage the game would apply.</param>
        /// <param name="factor">The factor at the moment of the hit; one or less applies the damage unchanged.</param>
        /// <returns>The damage to apply now.</returns>
        public int Apply(int damage, double factor)
        {
            if (damage <= 0 || factor <= 1)
            {
                return damage;
            }

            var owed = _carry + damage / factor;
            var now = (int)Math.Floor(owed + Tolerance);
            _carry = Math.Max(0, owed - now);
            return now;
        }
    }
}
