using System.Linq;
using Sincroniza.Client.Barrier;
using Sincroniza.Protocol;
using UnityEngine;
using Xunit;

namespace Sincroniza.Client.Tests.Barrier
{
    /// <summary>
    /// A boss woken by its own area runs only on the scene host. Every player arrives by standing in that area,
    /// and another player's body in it is not the scene host's arrival.
    /// </summary>
    public class StartAreaTests
    {
        private static ActionConfirmationTests.Client Refight()
        {
            StartArea.Inside = false;
            WaitGate.Left = 0f;
            WaitGate.Right = 30f;
            var test = new ActionConfirmationTests.Client("hornet-1", state: "Refight Ready");
            HeroController.instance.transform.position = new Vector2(10f, 0f);
            return test;
        }

        [Fact]
        public void Another_players_body_waking_the_boss_is_not_this_players_arrival()
        {
            try
            {
                var test = Refight();
                test.StartMachine.SendEvent(test.Start.Event);
                test.ClientBarrier.Tick(false);
                Assert.Empty(test.Arrivals);
                Assert.Null(test.ClientBarrier.WaitingAt);
                Assert.Equal(0, test.Wakes);
            }
            finally
            {
                StartArea.Inside = false;
            }
        }

        [Fact]
        public void Standing_in_the_area_arrives_once_though_the_boss_never_runs_here()
        {
            try
            {
                var test = Refight();
                StartArea.Inside = true;
                test.ClientBarrier.Tick(false);
                test.ClientBarrier.Tick(false);
                Assert.Single(test.Arrivals);
                Assert.Equal(test.Fight.Id, test.ClientBarrier.WaitingAt);
                Assert.Equal(0, test.Wakes);
            }
            finally
            {
                StartArea.Inside = false;
            }
        }

        [Fact]
        public void A_stopped_boss_machine_is_not_set_off_by_its_area()
        {
            try
            {
                var test = Refight();
                test.StartMachine.enabled = false;
                StartArea.Inside = true;
                test.ClientBarrier.Tick(false);
                Assert.Empty(test.Arrivals);
                Assert.Null(test.ClientBarrier.WaitingAt);
            }
            finally
            {
                StartArea.Inside = false;
            }
        }

        [Fact]
        public void The_area_counts_where_hkmp_switched_the_original_boss_off()
        {
            try
            {
                var test = Refight();
                test.Boss.activeInHierarchy = false;
                StartArea.Inside = true;
                test.ClientBarrier.Tick(false);
                Assert.Single(test.Arrivals);
            }
            finally
            {
                StartArea.Inside = false;
            }
        }

        [Fact]
        public void The_boss_woken_by_its_area_counts_when_this_knight_stands_in_it()
        {
            try
            {
                var test = Refight();
                StartArea.Inside = true;
                test.StartMachine.SendEvent(test.Start.Event);
                Assert.Equal(test.Fight.Id, test.ClientBarrier.WaitingAt);
                Assert.Equal(0, test.Wakes);
            }
            finally
            {
                StartArea.Inside = false;
            }
        }

        [Fact]
        public void A_release_wakes_the_boss_through_its_area_start_when_nobody_stood_in_it_here()
        {
            try
            {
                var test = Refight();
                test.Receive(new BarrierStatusPacket { FightId = test.Fight.Id, Waiting = 1, Required = 2, HasPoint = true, X = 10f, Y = 0f });
                test.ClientBarrier.Tick(false);
                test.Receive(new BarrierReleasePacket { FightId = test.Fight.Id });
                Assert.Equal(1, test.Wakes);
                Assert.Equal("Native Start", test.StartMachine.ActiveStateName);
            }
            finally
            {
                StartArea.Inside = false;
            }
        }
    }
}
