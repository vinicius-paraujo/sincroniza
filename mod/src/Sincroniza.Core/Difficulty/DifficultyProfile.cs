using System.Collections.Generic;

namespace Sincroniza.Core.Difficulty
{
    /// <summary>
    /// One kind of difficulty change applied to an entity. New kinds, such as attack speed or summons per second,
    /// are added here without changing the existing ones.
    /// </summary>
    public enum Adjustment
    {
        /// <summary>The damage the entity receives is divided by the curve's factor, so its health effectively grows by it.</summary>
        DamageTaken,
    }

    /// <summary>
    /// The adjustments an entity gets as the number of players grows, each with its own curve. Entities without a
    /// profile keep the game's behaviour.
    /// </summary>
    public sealed class DifficultyProfile
    {
        // Bosses and elites are fought one at a time, so the whole group strikes the same target.
        public static readonly DifficultyProfile Boss = new DifficultyProfile("boss", (Adjustment.DamageTaken, new LogarithmicCurve(1)));
        public static readonly DifficultyProfile Elite = new DifficultyProfile("elite", (Adjustment.DamageTaken, new LogarithmicCurve(1)));
        // Arena waves split the group across several smaller enemies, so each one grows half as fast.
        public static readonly DifficultyProfile Encounter = new DifficultyProfile("encounter", (Adjustment.DamageTaken, new LogarithmicCurve(0.5)));

        private readonly Dictionary<Adjustment, IScalingCurve> _curves = new Dictionary<Adjustment, IScalingCurve>();

        public DifficultyProfile(string name, params (Adjustment adjustment, IScalingCurve curve)[] curves)
        {
            Name = name;
            foreach (var (adjustment, curve) in curves) _curves[adjustment] = curve;
        }

        public string Name { get; }

        /// <returns>The curve of the adjustment, or null when this profile does not apply it.</returns>
        public IScalingCurve Curve(Adjustment adjustment) => _curves.TryGetValue(adjustment, out var curve) ? curve : null;
    }
}
