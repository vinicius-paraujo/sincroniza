using System.Collections.Generic;
using System.Linq;
using Sincroniza.Debug.Core.Handover;
using Xunit;

namespace Sincroniza.Debug.Core.Tests;

public class ProgressTrackerTests
{
    private static BossPulse Pulse(string state, int health = 100, float x = 49.4f, bool reachable = true, bool dead = false) =>
        new BossPulse { Entity = "5 MassiveMossCharger", State = state, Health = health, X = x, Y = 9.8f, Reachable = reachable, Dead = dead };

    private static List<Finding> Run(ProgressTracker tracker, double from, double to, System.Func<double, BossPulse> pulse)
    {
        var found = new List<Finding>();
        for (double t = from; t <= to + 1e-9; t += 0.1) found.AddRange(tracker.Observe(t, pulse(t)));
        return found;
    }

    // The pilot's failure: after a change of host in the middle of a dive, the boss stayed in Hidden with full
    // health, invincible and without a body, while the room changed hands every few seconds.
    [Fact]
    public void A_boss_stuck_hidden_across_changes_of_host_is_reported()
    {
        var tracker = new ProgressTracker();
        tracker.FightActive(true, 0);
        List<Finding> found = Run(tracker, 0, 70, t => Pulse(t < 5 ? "Submerge " + (int)(t + 1) : "Hidden", reachable: t < 5));
        Assert.Single(found, f => f.Code == "NOPROGRESS");
        Assert.Single(found, f => f.Code == "UNREACHABLE");
        BossRecord record = tracker.Bosses.Values.Single();
        Assert.InRange(record.LongestWithoutProgress, 64, 66);
        Assert.Equal("Hidden", record.LongestWithoutProgressState);
    }

    // A dive keeps the boss invincible for a long stretch; the control fights reached 16 s without a stall.
    [Fact]
    public void A_long_dive_is_not_reported_as_unreachable()
    {
        var tracker = new ProgressTracker();
        tracker.FightActive(true, 0);
        string[] states = new[] { "Submerge 1", "Hidden", "Emerge", "In Air" };
        Assert.Empty(Run(tracker, 0, 20, t => Pulse(states[(int)(t / 5) % states.Length], reachable: false)));
    }

    [Fact]
    public void A_fighting_boss_is_not_reported()
    {
        var tracker = new ProgressTracker();
        tracker.FightActive(true, 0);
        string[] states = new[] { "Charge", "Hit Left", "Submerge 1", "Hidden", "Emerge" };
        Assert.Empty(Run(tracker, 0, 60, t => Pulse(states[(int)(t / 3) % states.Length], reachable: (int)(t / 3) % states.Length != 3)));
    }

    // Hornet keeps her needle switched off until she throws it, which can take longer than any limit.
    [Fact]
    public void A_part_switched_off_until_used_is_not_judged()
    {
        var tracker = new ProgressTracker();
        tracker.FightActive(true, 0);
        Assert.Empty(Run(tracker, 0, 60, t => new BossPulse { Entity = "12 HornetNeedle", State = "Control=", Active = false }));
        List<Finding> found = Run(tracker, 60.1, 65, t => new BossPulse { Entity = "12 HornetNeedle", State = "Control=Out", Reachable = true });
        Assert.Empty(found);
    }

    [Fact]
    public void Losing_health_is_progress_even_in_one_state()
    {
        var tracker = new ProgressTracker();
        tracker.FightActive(true, 0);
        Assert.Empty(Run(tracker, 0, 30, t => Pulse("Charge", health: 100 - (int)t)));
    }

    [Fact]
    public void Moving_is_progress_even_in_one_state()
    {
        var tracker = new ProgressTracker();
        tracker.FightActive(true, 0);
        Assert.Empty(Run(tracker, 0, 30, t => Pulse("Charge", x: (float)t)));
    }

    [Fact]
    public void Nothing_is_judged_before_the_fight()
    {
        var tracker = new ProgressTracker();
        Assert.Empty(Run(tracker, 0, 30, _ => Pulse("Sleep", reachable: false)));
        tracker.FightActive(true, 30);
        Assert.Empty(Run(tracker, 30, 35, _ => Pulse("Sleep", reachable: false)));
    }

    [Fact]
    public void A_dead_boss_is_not_reported()
    {
        var tracker = new ProgressTracker();
        tracker.FightActive(true, 0);
        Assert.Empty(Run(tracker, 0, 30, _ => Pulse("Death", health: 0, reachable: false, dead: true)));
    }

    [Fact]
    public void A_second_stuck_spell_is_reported_again()
    {
        var tracker = new ProgressTracker();
        tracker.FightActive(true, 0);
        List<Finding> found = Run(tracker, 0, 50, t => Pulse(t < 20 ? "Hidden" : t < 21 ? "Emerge" : "Charge"));
        Assert.Equal(2, found.Count(f => f.Code == "NOPROGRESS"));
    }

    [Fact]
    public void The_summary_declares_the_worst_spell_even_below_the_limits()
    {
        var tracker = new ProgressTracker();
        tracker.FightActive(true, 0);
        Assert.Empty(Run(tracker, 0, 8, t => Pulse("Hidden", reachable: false)));
        Assert.Contains("longest without progress 8.0 s (Hidden)", tracker.Summary().Single());
        Assert.Contains("longest unreachable 8.0 s", tracker.Summary().Single());
    }
}
