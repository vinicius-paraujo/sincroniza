using System;

namespace Sincroniza.Core.Difficulty
{
    /// <summary>
    /// How strongly an adjustment grows with the number of players. The factor is one for a single player; each
    /// adjustment decides what the factor does, such as dividing damage or shortening waits.
    /// </summary>
    public interface IScalingCurve
    {
        double Factor(int players);
    }

    /// <summary>
    /// The factor is 1 + k ln N. Not every player can strike at once, and arenas spread them across several
    /// enemies, so a factor of N made each player land as many hits as alone and dragged fights out. The log
    /// still grows with the group, but each player's share of the hits shrinks as it grows.
    /// </summary>
    public sealed class LogarithmicCurve : IScalingCurve
    {
        public LogarithmicCurve(double k) { K = k; }

        public double K { get; }

        public double Factor(int players) => 1 + K * Math.Log(Math.Max(1, players));
    }
}
