using Sincroniza.Debug.Core.Handover;
using Xunit;

namespace Sincroniza.Debug.Core.Tests;

public class HandoverScheduleTests
{
    [Fact]
    public void Nothing_is_due_before_the_schedule_begins()
    {
        var schedule = new HandoverSchedule(1, 0.2, 0.5, 10);
        Assert.False(schedule.Started);
        Assert.False(schedule.Due(1000));
    }

    [Fact]
    public void Bursts_are_separated_by_the_pause()
    {
        var schedule = new HandoverSchedule(1, 0.2, 0.5, 100, burst: 3, pauseSeconds: 4);
        schedule.Begin(0);
        double now = 0;
        for (int i = 1; i <= 6; i++)
        {
            now = schedule.Next;
            schedule.Happened(now);
            double gap = schedule.Next - now;
            if (i % 3 == 0) Assert.Equal(4, gap, 6);
            else Assert.InRange(gap, 0.2, 0.5);
        }
    }

    [Fact]
    public void Without_bursts_every_delay_is_in_the_interval()
    {
        var schedule = new HandoverSchedule(2, 1.5, 4.5, 100);
        schedule.Begin(0);
        for (int i = 0; i < 20; i++)
        {
            double now = schedule.Next;
            schedule.Happened(now);
            Assert.InRange(schedule.Next - now, 1.5, 4.5);
        }
    }

    [Fact]
    public void A_burst_needs_a_pause()
    {
        Assert.Throws<ScenarioException>(() => new HandoverSchedule(1, 0.2, 0.5, 10, burst: 3, pauseSeconds: 0));
    }
}
