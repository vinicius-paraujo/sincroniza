using System.Linq;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Hero;
using Sincroniza.Protocol;
using UnityEngine;
using Xunit;

namespace Sincroniza.Client.Tests.Barrier
{
    /// <summary>
    /// Behind Sincroniza's gates a knight waits anywhere between them, so moving inside must never change the count.
    /// </summary>
    public class WaitGateTests
    {
        private static ActionConfirmationTests.Client Arena()
        {
            WaitGate.Left = 0f;
            WaitGate.Right = 30f;
            var test = new ActionConfirmationTests.Client("false-knight", state: "Detect");
            HeroController.instance.transform.position = new Vector2(10f, 0f);
            return test;
        }

        private static bool Solid(ActionConfirmationTests.Client test) =>
            ((WaitGate)typeof(BarrierClient).GetField("_gate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .GetValue(test.ClientBarrier)).IsSolid;

        private static int Departures(ActionConfirmationTests.Client test) =>
            test.Sent.OfType<BarrierUpdatePacket>().Count(p => !p.Waiting && !p.Query);

        private static void Status(ActionConfirmationTests.Client test, ushort waiting) => test.Receive(new BarrierStatusPacket
        {
            FightId = test.Fight.Id,
            Waiting = waiting,
            Required = 2,
            HasPoint = waiting > 0,
            X = 10f,
            Y = 0f,
        });

        [Fact]
        public void A_waiting_knight_moving_between_the_gates_is_counted_once()
        {
            var test = Arena();
            test.StartMachine.SendEvent(test.Start.Event);
            Status(test, 1);
            foreach (var x in new[] { 2f, 28f, 15f, 1f })
            {
                HeroController.instance.transform.position = new Vector2(x, 0f);
                test.ClientBarrier.Tick(false);
                Status(test, 1);
            }
            Assert.Single(test.Arrivals);
            Assert.Equal(0, Departures(test));
            Assert.Equal(test.Fight.Id, test.ClientBarrier.WaitingAt);
            Assert.Equal(0, test.Wakes);
        }

        [Fact]
        public void A_player_outside_arrives_by_crossing_the_gate_and_is_not_walked_to_the_other_knight()
        {
            var test = Arena();
            HeroController.instance.transform.position = new Vector2(40f, 0f);
            Status(test, 1);
            test.ClientBarrier.Tick(false);
            Assert.Empty(test.Arrivals);
            HeroController.instance.transform.position = new Vector2(25f, 0f);
            test.ClientBarrier.Tick(false);
            test.ClientBarrier.Tick(false);
            Assert.Single(test.Arrivals);
            Assert.True(test.Arrivals.Single().InsideGates);
            Assert.Equal(25f, HeroController.instance.transform.position.x);
        }

        [Fact]
        public void Giving_up_stops_counting_until_the_knight_leaves_and_comes_back_in()
        {
            var test = Arena();
            test.StartMachine.SendEvent(test.Start.Event);
            Status(test, 1);
            test.ClientBarrier.Tick(true);
            Assert.Equal(1, Departures(test));
            Assert.Null(test.ClientBarrier.WaitingAt);

            // Still inside after giving up: no new arrival, even with someone else waiting.
            Status(test, 1);
            test.ClientBarrier.Tick(false);
            test.ClientBarrier.Tick(false);
            Assert.Single(test.Arrivals);

            HeroController.instance.transform.position = new Vector2(40f, 0f);
            test.ClientBarrier.Tick(false);
            HeroController.instance.transform.position = new Vector2(20f, 0f);
            test.ClientBarrier.Tick(false);
            Assert.Equal(2, test.Arrivals.Count());
            Assert.Equal(test.Fight.Id, test.ClientBarrier.WaitingAt);
        }

        [Fact]
        public void A_release_begins_the_fight_when_the_knights_waited_without_touching_its_trigger()
        {
            var test = Arena();
            Status(test, 1);
            test.ClientBarrier.Tick(false);
            test.ClientBarrier.Tick(false);
            Assert.Single(test.Arrivals);
            Assert.Equal(0, test.Wakes);
            test.Receive(new BarrierReleasePacket { FightId = test.Fight.Id });
            Assert.Equal(1, test.Wakes);
            Assert.Equal("Native Start", test.StartMachine.ActiveStateName);
            Assert.Single(test.Arrivals);
        }

        [Fact]
        public void A_release_after_the_trigger_was_reached_begins_the_fight_once()
        {
            var test = Arena();
            test.StartMachine.SendEvent(test.Start.Event);
            test.Receive(new BarrierReleasePacket { FightId = test.Fight.Id });
            Assert.Equal(1, test.Wakes);
        }

        [Fact]
        public void A_fight_begun_outside_the_gates_walks_the_knight_in_before_they_turn_solid()
        {
            var test = Arena();
            HeroController.instance.transform.position = new Vector2(-2f, 0f);
            test.StartMachine.SendEvent(test.Start.Event);
            Assert.False(Solid(test));
            Assert.Equal(test.Fight.Id, test.ClientBarrier.WaitingAt);
            Assert.Equal(15f, HeroController.instance.transform.position.x);
            test.ClientBarrier.Tick(false);
            Assert.True(Solid(test));
            Assert.False(HeroLock.Locked);
            Assert.Single(test.Arrivals);
        }
    }
}
