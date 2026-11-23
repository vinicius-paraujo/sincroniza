using System;

namespace Sincroniza.Debug.Core.Handover;

/// <summary>
/// When the next forced change of scene host happens. The delays come from a seeded generator, so a run that
/// found a failure can be repeated with the same instants.
/// </summary>
/// <remarks>
/// With a burst size, the changes come in bursts of that many, each at the usual random delay, separated by a
/// fixed pause. A boss restarts its current state on every change of host, so changes faster than its states last
/// would freeze it; the pause lets it finish its moves between bursts.
/// </remarks>
public sealed class HandoverSchedule
{
    private readonly Random _random;
    private readonly double _min, _max, _pause;
    private readonly int _limit, _burst;

    public HandoverSchedule(int seed, double minSeconds, double maxSeconds, int limit, int burst = 0, double pauseSeconds = 0)
    {
        if (minSeconds <= 0 || maxSeconds < minSeconds) throw new ScenarioException("The handover interval needs 0 < min <= max.");
        if (limit <= 0) throw new ScenarioException("The handover count must be positive.");
        if (burst < 0 || (burst > 0 && pauseSeconds <= 0)) throw new ScenarioException("A handover burst needs a positive size and pause.");
        _random = new Random(seed);
        _min = minSeconds;
        _max = maxSeconds;
        _limit = limit;
        _burst = burst;
        _pause = pauseSeconds;
        Seed = seed;
    }

    public int Seed { get; }
    public int Done { get; private set; }
    public double Next { get; private set; } = double.NaN;
    public bool Finished => Done >= _limit;
    public bool Started => !double.IsNaN(Next);

    /// <summary>Sets the first instant, counted from the moment the schedule starts.</summary>
    public void Begin(double now) => Next = now + Delay();

    /// <summary>Whether a change is due now. A change that cannot happen, with nobody else in the room, waits.</summary>
    public bool Due(double now) => Started && !Finished && now >= Next;

    public void Happened(double now)
    {
        Done++;
        Next = now + (_burst > 0 && Done % _burst == 0 ? _pause : Delay());
    }

    private double Delay() => _min + _random.NextDouble() * (_max - _min);
}
