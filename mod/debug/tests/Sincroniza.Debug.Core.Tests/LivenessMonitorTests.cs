using System.Collections.Generic;
using System.Linq;
using Sincroniza.Debug.Core.Handover;
using Xunit;

namespace Sincroniza.Debug.Core.Tests
{
    public class LivenessMonitorTests
    {
        private static BodySample Boss(string state, int health = 100, bool dead = false, bool falling = false, bool outOfRoom = false) =>
            new BodySample
            {
                Entity = "boss",
                HasHealth = true,
                Health = health,
                Dead = dead,
                Shown = true,
                Falling = falling,
                OutOfRoom = outOfRoom,
                States = new Dictionary<string, string> { ["Control"] = state },
            };

        private static List<Finding> Run(LivenessMonitor monitor, double from, double to, System.Func<double, BodySample> body)
        {
            var found = new List<Finding>();
            for (var t = from; t <= to + 1e-9; t += 0.1)
            {
                found.AddRange(monitor.Observe(t, body(t)));
                found.AddRange(monitor.Tick(t));
            }
            return found;
        }

        [Fact]
        public void A_resumed_state_left_in_time_is_not_a_finding()
        {
            var monitor = new LivenessMonitor();
            monitor.TookRole(0);
            var found = Run(monitor, 0, 10, t => Boss(t < 2 ? "Charge" : "Hit Left"));
            Assert.Empty(found);
            Assert.Contains(monitor.Dwells, dwell => dwell.State == "Charge" && dwell.Resumed && dwell.Seconds > 1.8);
        }

        [Fact]
        public void A_resumed_state_never_left_is_reported_once()
        {
            var monitor = new LivenessMonitor();
            monitor.TookRole(0);
            var found = Run(monitor, 0, 20, _ => Boss("Attack Choice"));
            Assert.Single(found, f => f.Code == "L1");
        }

        [Fact]
        public void The_same_failure_after_a_later_change_counts_again()
        {
            var monitor = new LivenessMonitor();
            monitor.TookRole(0);
            Run(monitor, 0, 8, _ => Boss("Attack Choice"));
            monitor.LostRole();
            monitor.TookRole(9);
            var found = Run(monitor, 9, 17, _ => Boss("Attack Choice"));
            Assert.Single(found, f => f.Code == "L1");
        }

        [Fact]
        public void A_state_that_waits_for_the_world_is_not_resumed_late()
        {
            var monitor = new LivenessMonitor();
            monitor.TookRole(0);
            Assert.Empty(Run(monitor, 0, 20, _ => Boss("Sleep")));
        }

        [Fact]
        public void A_room_run_from_its_start_has_no_resumed_states()
        {
            var monitor = new LivenessMonitor();
            monitor.RunsFromStart();
            Assert.Empty(Run(monitor, 0, 10, _ => Boss("Attack Choice")));
        }

        [Fact]
        public void A_copy_that_does_not_run_the_room_is_not_judged()
        {
            var monitor = new LivenessMonitor();
            Assert.Empty(Run(monitor, 0, 20, _ => Boss("Attack Choice", health: -5)));
        }

        [Fact]
        public void An_enemy_alive_without_health_is_reported()
        {
            var monitor = new LivenessMonitor();
            monitor.RunsFromStart();
            var found = Run(monitor, 0, 4, t => Boss("Charge" + (int)t, health: -12));
            Assert.Single(found, f => f.Code == "L2");
        }

        [Fact]
        public void A_dead_enemy_without_health_is_not_reported()
        {
            var monitor = new LivenessMonitor();
            monitor.RunsFromStart();
            Assert.Empty(Run(monitor, 0, 4, t => Boss("Death", health: -12, dead: true)));
        }

        [Fact]
        public void A_body_falling_with_no_collider_is_reported()
        {
            var monitor = new LivenessMonitor();
            monitor.RunsFromStart();
            var found = Run(monitor, 0, 3, t => Boss("In Air" + (int)t, falling: true));
            Assert.Single(found, f => f.Code == "L6");
        }

        [Fact]
        public void A_body_outside_the_room_is_reported_at_once()
        {
            var monitor = new LivenessMonitor();
            monitor.RunsFromStart();
            var found = monitor.Observe(0, Boss("In Air", outOfRoom: true));
            Assert.Single(found, f => f.Code == "L6");
        }

        [Fact]
        public void A_still_spawned_hazard_is_reported_and_room_hazards_are_not()
        {
            var monitor = new LivenessMonitor();
            var found = new List<Finding>();
            for (var t = 0.0; t <= 5; t += 0.1)
            {
                found.AddRange(monitor.ObserveHazard(t, "shot", false, 3, 4));
                found.AddRange(monitor.ObserveHazard(t, "thorns", true, 1, 1));
            }
            Assert.Single(found);
            Assert.Equal("shot", found[0].Key);
        }

        [Fact]
        public void A_moving_hazard_is_not_reported()
        {
            var monitor = new LivenessMonitor();
            var found = new List<Finding>();
            for (var t = 0.0; t <= 5; t += 0.1) found.AddRange(monitor.ObserveHazard(t, "shot", false, (float)t, 4));
            Assert.Empty(found);
        }

        [Fact]
        public void A_fight_that_does_not_end_after_its_boss_died_is_reported()
        {
            var monitor = new LivenessMonitor();
            monitor.FightActive(true, 0);
            monitor.BossDied(1);
            Assert.Empty(monitor.Tick(10));
            Assert.Single(monitor.Tick(11.5), f => f.Code == "L4");
        }

        [Fact]
        public void A_fight_that_ends_after_its_boss_died_is_not_reported()
        {
            var monitor = new LivenessMonitor();
            monitor.FightActive(true, 0);
            monitor.BossDied(1);
            monitor.FightActive(false, 3);
            Assert.Empty(monitor.Tick(20));
        }

        [Fact]
        public void The_schedule_repeats_with_the_same_seed()
        {
            double[] Instants(int seed)
            {
                var schedule = new HandoverSchedule(seed, 1.5, 4.5, 5);
                schedule.Begin(0);
                var list = new List<double>();
                while (!schedule.Finished)
                {
                    list.Add(schedule.Next);
                    schedule.Happened(schedule.Next);
                }
                return list.ToArray();
            }

            Assert.Equal(Instants(7), Instants(7));
            Assert.NotEqual(Instants(7), Instants(8));
            var gaps = Instants(7).Zip(Instants(7).Skip(1), (a, b) => b - a);
            Assert.All(gaps, gap => Assert.InRange(gap, 1.5, 4.5));
        }

        [Fact]
        public void A_change_waits_until_it_is_due()
        {
            var schedule = new HandoverSchedule(1, 2, 2, 3);
            schedule.Begin(10);
            Assert.False(schedule.Due(11.9));
            Assert.True(schedule.Due(12));
        }
    }
}
