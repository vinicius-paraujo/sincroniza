using System;

namespace Sincroniza.Core.Difficulty {
    /// <summary>
    /// How strongly an adjustment grows with the number of players. The factor is one for a single player; each
    /// adjustment decides what the factor does, such as dividing damage or shortening waits.
    /// </summary>
    public interface IScalingCurve {
        double Factor(int players);
    }

    /// <summary>The factor is N: with four players, a hit counts for a quarter.</summary>
    public sealed class PerPlayerCurve : IScalingCurve {
        public static readonly PerPlayerCurve Instance = new PerPlayerCurve();

        public double Factor(int players) => Math.Max(1, players);
    }
}
