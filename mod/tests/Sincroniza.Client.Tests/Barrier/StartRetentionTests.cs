using System;
using System.Collections.Generic;
using System.Linq;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Hero;
using Sincroniza.Client.StateMachines;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using HutongGames.PlayMaker;
using UnityEngine;
using UnityEngine.SceneManagement;
using Sincroniza.Protocol;
using Xunit;
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Sincroniza.Client.Tests.Barrier
{
    public class StartRetentionTests
    {
        public StartRetentionTests()
        {
            MonoMod.RuntimeDetour.Hook.Enter = null;
            MonoMod.RuntimeDetour.Hook.Event = null;
        }
        private static BossFight Fight() => new BossFight
        {
            Id = "test",
            Scenes = new List<string> { "room" },
            Bosses = new List<string> { "Boss" },
            Starts = new List<FightStart> {
                new FightStart { Object = "Boss", Fsm = "Control", FromState = "Sleep", Event = "HIT" },
            },
        };
        private static PlayMakerFSM Machine(Scene scene, Action wake)
        {
            var fsm = new PlayMakerFSM(new GameObject("Boss", scene), "Control");
            var sleep = new FsmState(fsm.Fsm) { Name = "Sleep" };
            var awake = new FsmState(fsm.Fsm) { Name = "Wake", Actions = new FsmStateAction[] { new Run(wake) } };
            sleep.Transitions = new[] { new FsmTransition { FsmEvent = FsmEvent.GetFsmEvent("HIT"), ToState = "Wake", ToFsmState = awake } };
            fsm.Fsm.States = new[] { sleep, awake };
            return fsm;
        }
        [Fact]
        public void Cancelling_a_timed_confirmation_runs_cleanup_instead_of_replaying_the_confirmation()
        {
            var scene = new Scene("room"); var reached = 0; var cleaned = 0;
            var fsm = Machine(scene, () => { });
            var cleanup = new FsmState(fsm.Fsm) { Name = "End", Actions = new FsmStateAction[] { new Run(() => cleaned++) } };
            fsm.Fsm.States = fsm.Fsm.States.Concat(new[] { cleanup }).ToArray();
            fsm.Fsm.GetState("Sleep").Actions = new FsmStateAction[] { new Run(() => fsm.SendEvent("HIT")) };
            var hold = FsmHold.Install(fsm, "Sleep", "HIT", () => reached++, "End");
            fsm.SetState("Sleep"); Assert.True(hold.IsHeld);
            hold.Rearm(); Assert.Equal("End", fsm.ActiveStateName); Assert.Equal(1, reached); Assert.Equal(1, cleaned);
        }

        [Fact]
        public void A_global_transition_cannot_escape_the_hold_but_runs_after_release()
        {
            var wakes = 0; var scene = new Scene("room");
            var fsm = Machine(scene, () => wakes++);
            fsm.Fsm.GlobalTransitions = new[] { new FsmTransition { FsmEvent = FsmEvent.GetFsmEvent("STUN"), ToState = "Wake" } };
            var starts = new FightStarts(new BossCatalog(new[] { Fight() }), new Log());
            starts.Register((_, __) => { });
            fsm.SetState("Sleep"); fsm.SendEvent("HIT"); fsm.SendEvent("STUN");
            Assert.True(Assert.Single(starts.Held).Hold.IsHeld); Assert.Equal(0, wakes);
            starts.Held.First().Hold.Release(); Assert.Equal(1, wakes);
            fsm.SendEvent("STUN"); Assert.Equal(2, wakes);
        }

        private static PlayMakerFSM ArenaWithEarlyEnd(Action opened)
        {
            var fsm = Machine(new Scene("room"), () => { });
            var killed = new FsmState(fsm.Fsm) { Name = "Enemy Killed", Actions = new FsmStateAction[] { new Run(opened) } };
            var sleep = fsm.Fsm.GetState("Sleep");
            sleep.Transitions = sleep.Transitions.Concat(new[] { new FsmTransition { FsmEvent = FsmEvent.GetFsmEvent("KILLED"), ToState = "Enemy Killed", ToFsmState = killed } }).ToArray();
            fsm.Fsm.States = fsm.Fsm.States.Concat(new[] { killed }).ToArray();
            return fsm;
        }

        [Fact]
        public void The_declared_early_end_passes_the_hold_and_ends_the_wait()
        {
            var opened = 0; var ended = new List<string>();
            var fsm = ArenaWithEarlyEnd(() => opened++);
            var fight = Fight(); fight.Starts[0].EarlyEnd = "KILLED";
            var starts = new FightStarts(new BossCatalog(new[] { fight }), new Log()) { EndedEarly = ended.Add };
            starts.Register((_, __) => { });
            fsm.SetState("Sleep"); fsm.SendEvent("HIT"); Assert.True(starts.Held.First().Hold.IsHeld);
            fsm.SendEvent("KILLED");
            Assert.Equal("Enemy Killed", fsm.ActiveStateName); Assert.Equal(1, opened); Assert.Equal(new[] { "test" }, ended);
            starts.Held.First().Hold.Release(); Assert.Equal("Enemy Killed", fsm.ActiveStateName);
        }

        [Fact]
        public void An_undeclared_early_end_is_still_swallowed_by_the_hold()
        {
            var opened = 0; var ended = new List<string>();
            var fsm = ArenaWithEarlyEnd(() => opened++);
            var starts = new FightStarts(new BossCatalog(new[] { Fight() }), new Log()) { EndedEarly = ended.Add };
            starts.Register((_, __) => { });
            fsm.SetState("Sleep"); fsm.SendEvent("HIT"); fsm.SendEvent("KILLED");
            Assert.True(starts.Held.First().Hold.IsHeld); Assert.Equal(0, opened); Assert.Empty(ended);
        }

        [Fact]
        public void A_native_start_is_retained_before_wake_side_effects_and_released_once()
        {
            var wakes = 0; var reached = 0;
            var fsm = Machine(new Scene("room"), () => wakes++);
            var original = fsm.Fsm.States.ToArray();
            var hold = FsmHold.Install(fsm, "Sleep", "HIT", () => reached++);
            fsm.SetState("Sleep"); fsm.SendEvent("HIT");
            Assert.True(hold.IsHeld); Assert.Equal(1, reached); Assert.Equal(0, wakes);
            Assert.Equal(original, fsm.Fsm.States.Take(2)); // Native state/action indices are network addresses in HKMP.
            fsm.SendEvent("HIT"); Assert.Equal(0, wakes);
            hold.Release(); hold.Release(); Assert.Equal(1, wakes);
        }
        [Fact]
        public void Rearming_returns_to_the_native_sleep_state_without_waking()
        {
            var wakes = 0; var reached = 0;
            var fsm = Machine(new Scene("room"), () => wakes++);
            var hold = FsmHold.Install(fsm, "Sleep", "HIT", () => reached++);
            fsm.SetState("Sleep"); fsm.SendEvent("HIT"); hold.Rearm();
            Assert.Equal("Sleep", fsm.ActiveStateName); Assert.Equal(0, wakes);
            fsm.SendEvent("HIT"); Assert.Equal(2, reached); Assert.True(hold.IsHeld);
        }
        [Fact]
        public void A_new_fsm_after_scene_loading_is_bound_before_its_first_native_state()
        {
            var scene = new Scene("room"); var wakes = 0; var reached = 0;
            var starts = new FightStarts(new BossCatalog(new[] { Fight() }), new Log());
            starts.Register((_, __) => reached++);
            starts.InstallIn(scene, (_, __) => reached++);
            var fsm = Machine(scene, () => wakes++);
            fsm.SetState("Sleep"); fsm.SendEvent("HIT");
            Assert.Equal(1, reached); Assert.Equal(0, wakes);
            Assert.True(Assert.Single(starts.Held).Hold.IsHeld);
            Assert.True(starts.IsHeldBoss(new HealthManager { gameObject = fsm.gameObject }));
            starts.InstallIn(scene, (_, __) => reached++);
            Assert.Single(starts.Held);
        }
        [Fact]
        public void An_enemy_of_a_held_arena_cannot_be_hurt_until_the_start_is_released()
        {
            var scene = new Scene("room");
            var starts = new FightStarts(new BossCatalog(new[] { Fight() }), new Log());
            starts.Register((_, __) => { });
            starts.InstallIn(scene, (_, __) => { });
            var fsm = Machine(scene, () => { });
            var enemy = new HealthManager { gameObject = new GameObject("Spitter", scene), battleScene = fsm.gameObject };
            var stranger = new HealthManager { gameObject = new GameObject("Spitter", scene), battleScene = new GameObject("Other", scene) };
            Assert.False(starts.IsHeldBoss(enemy));
            fsm.SetState("Sleep"); fsm.SendEvent("HIT");
            Assert.True(starts.IsHeldBoss(enemy));
            Assert.False(starts.IsHeldBoss(stranger));
            Assert.Single(starts.Held).Hold.Release();
            Assert.False(starts.IsHeldBoss(enemy));
        }
        [Fact]
        public void A_wait_begun_in_mid_air_keeps_the_jump_until_the_knight_lands()
        {
            var body = new GameObject("Knight", new Scene("room"));
            HeroController.instance = new HeroController { gameObject = body };
            HeroController.instance.cState.onGround = false;
            PlayerData.instance.SetBool("isInvincible", false);
            var freeze = new HeroFreeze();
            freeze.Freeze();
            freeze.Hold();
            Assert.True(HeroController.instance.acceptingInput);
            Assert.True(PlayerData.instance.GetBool("isInvincible"));
            HeroController.instance.cState.onGround = true;
            freeze.Hold();
            Assert.False(HeroController.instance.acceptingInput);
            freeze.Unfreeze();
        }

        [Fact]
        public void A_knight_that_never_lands_is_held_once_pinned()
        {
            var body = new GameObject("Knight", new Scene("room"));
            HeroController.instance = new HeroController { gameObject = body };
            HeroController.instance.cState.onGround = false;
            var freeze = new HeroFreeze();
            freeze.Freeze();
            freeze.Pin();
            Assert.False(HeroController.instance.acceptingInput);
            freeze.Unfreeze();
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Settled_wait_stops_gravity_and_restores_prior_physics_and_invincibility(bool invincible)
        {
            var body = new GameObject("Knight", new Scene("room"));
            body.Body.constraints = RigidbodyConstraints2D.FreezeRotation;
            HeroController.instance = new HeroController { gameObject = body };
            HeroController.instance.transform.position = new Vector2(3f, 1f);
            PlayerData.instance.SetBool("isInvincible", invincible);
            var freeze = new HeroFreeze(); freeze.Freeze(); freeze.Freeze();
            Assert.False(HeroController.instance.acceptingInput);
            // A dash or fall must finish before the knight is pinned; only the pin stops physics.
            Assert.Equal(RigidbodyConstraints2D.FreezeRotation, body.Body.constraints);
            freeze.Pin();
            Assert.Equal(RigidbodyConstraints2D.FreezeAll, body.Body.constraints);
            Assert.Equal(3f, HeroController.instance.transform.position.x);
            Assert.True(PlayerData.instance.GetBool("isInvincible"));
            freeze.Unfreeze(); freeze.Unfreeze();
            Assert.True(HeroController.instance.acceptingInput);
            Assert.Equal(RigidbodyConstraints2D.FreezeRotation, body.Body.constraints);
            Assert.Equal(invincible, PlayerData.instance.GetBool("isInvincible"));
        }
        [Fact]
        public void A_knight_in_motion_walks_to_the_shared_point_and_reports_it_once_settled()
        {
            var test = new ActionConfirmationTests.Client("gruz-mother");
            HeroController.instance.transform.position = new Vector2(38f, 6f);
            test.Receive(new BarrierStatusPacket { FightId = "gruz-mother", Waiting = 1, Required = 2, HasPoint = true, X = 40f, Y = 6f });
            HeroController.instance.cState.dashing = true;
            test.Hit();
            Assert.Empty(test.Arrivals); Assert.Equal("gruz-mother", test.ClientBarrier.WaitingAt);
            test.ClientBarrier.Tick(false); Assert.Empty(test.Arrivals);
            HeroController.instance.cState.dashing = false;
            test.ClientBarrier.Tick(false);
            Assert.Single(test.Arrivals);
            Assert.Equal(40f, HeroController.instance.transform.position.x);
            Assert.Equal(40f, Assert.Single(test.Arrivals).X);
            Assert.Equal(RigidbodyConstraints2D.FreezeAll, HeroController.instance.gameObject.Body.constraints);
        }

        [Fact]
        public void Dying_while_waiting_withdraws_the_arrival_and_frees_the_knight()
        {
            // Other tests leave their clients subscribed to the static hook.
            Modding.ModHooks.Reset();
            var test = new ActionConfirmationTests.Client("gruz-mother");
            test.Hit(); Assert.Equal("gruz-mother", test.ClientBarrier.WaitingAt);
            Modding.ModHooks.Die();
            Assert.Null(test.ClientBarrier.WaitingAt);
            Assert.True(HeroController.instance.acceptingInput);
            Assert.Contains(test.Sent.OfType<BarrierUpdatePacket>(), p => !p.Waiting && !p.Query && p.FightId == "gruz-mother");
        }

        [Fact]
        public void A_knight_without_floor_beneath_waits_for_the_limit()
        {
            var test = new ActionConfirmationTests.Client("gruz-mother");
            GroundProbe.Floor = false;
            try
            {
                test.Hit(); Assert.Empty(test.Arrivals);
                test.ClientBarrier.Tick(false); Assert.Empty(test.Arrivals);
                GroundProbe.Floor = true;
                test.ClientBarrier.Tick(false); Assert.Single(test.Arrivals);
            }
            finally { GroundProbe.Floor = true; }
        }

        [Fact]
        public void A_racing_first_arrival_regains_control_and_must_walk_to_the_servers_point()
        {
            var test = new ActionConfirmationTests.Client("gruz-mother");
            HeroController.instance.transform.position = new Vector2(10f, 6f);
            test.Hit(); Assert.Single(test.Arrivals);
            test.Receive(new BarrierStatusPacket { FightId = "gruz-mother", Waiting = 2, Required = 3, HasPoint = true, X = 25f, Y = 6f });
            Assert.Equal(10f, HeroController.instance.transform.position.x);
            Assert.True(HeroController.instance.acceptingInput);
            Assert.Null(test.ClientBarrier.WaitingAt);
            test.ClientBarrier.Tick(false); Assert.Single(test.Arrivals);
            HeroController.instance.transform.position = new Vector2(23f, 6f);
            test.ClientBarrier.Tick(false);
            Assert.Equal(2, test.Arrivals.Count());
            // Once inside the area, the knight walks to the shared point itself.
            Assert.Equal(25f, HeroController.instance.transform.position.x);
        }

        [Fact]
        public void Rebinding_a_copied_wait_replaces_the_original_callback_without_appending_states()
        {
            var fsm = Machine(new Scene("room"), () => { });
            var old = 0; var current = 0;
            FsmHold.Install(fsm, "Sleep", "HIT", () => old++);
            var count = fsm.Fsm.States.Length;
            var hold = FsmHold.Install(fsm, "Sleep", "HIT", () => current++);
            fsm.SetState("Sleep"); fsm.SendEvent("HIT");
            Assert.Equal(count, fsm.Fsm.States.Length); Assert.Equal(0, old); Assert.Equal(1, current); Assert.True(hold.IsHeld);
        }
        [Fact]
        public void Each_body_has_its_own_hold_and_scene_removal_forgets_both()
        {
            var scene = new Scene("room");
            var a = Machine(scene, () => { }); var b = Machine(scene, () => { }); b.gameObject.name += "(Clone)";
            var starts = new FightStarts(new BossCatalog(new[] { Fight() }), new Log());
            starts.Register((_, __) => { }); starts.InstallIn(scene, (_, __) => { });
            a.SetState("Sleep"); b.SetState("Sleep"); a.SendEvent("HIT"); b.SendEvent("HIT");
            Assert.Equal(2, starts.Held.Count()); Assert.All(starts.Held, entry => Assert.True(entry.Hold.IsHeld));
            starts.Held.First().Hold.Release(); Assert.Single(starts.Held, entry => entry.Hold.IsHeld);
            starts.RemoveScene(scene); Assert.Empty(starts.Held);
        }
        private sealed class Run : FsmStateAction
        {
            private readonly Action _run; public Run(Action run) { _run = run; }
            public override void OnEnter() => _run();
        }
    }
    internal sealed class Log : ILog
    {
        public void Debug(string message) { }
        public void Info(string message) { }
        public void Warn(string message) { }
        public void Error(string message) => throw new Exception(message);
    }
}
