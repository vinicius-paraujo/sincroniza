using System;

namespace Sincroniza.Core.Bosses {
    /// <summary>
    /// Divides the damage one boss receives by the number of players. The fractions that do not make a whole
    /// point are carried to the next hit, so the total over a fight is the full damage divided by N.
    /// </summary>
    public sealed class DamageShare {
        // Guards against a carry such as 0.9999999 being floored to 0.
        private const double Tolerance = 1e-9;

        private double _carry;

        /// <param name="damage">The damage the game would apply.</param>
        /// <param name="players">N at the moment of the hit; one or fewer applies the damage unchanged.</param>
        /// <returns>The damage to apply now.</returns>
        public int Apply(int damage, int players) {
            if (damage <= 0 || players <= 1) {
                return damage;
            }

            var owed = _carry + (double) damage / players;
            var now = (int) Math.Floor(owed + Tolerance);
            _carry = Math.Max(0, owed - now);
            return now;
        }
    }
}
