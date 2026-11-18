using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Hkmp.Networking.Packet;
using HutongGames.PlayMaker;
using Newtonsoft.Json;
using Sincroniza.Client.Barrier;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using UnityEngine;
using UnityEngine.SceneManagement;
using Xunit;

namespace Sincroniza.Client.Tests.Barrier
{
    public class ActionConfirmationTests
    {
        [Theory]
        [InlineData("hornet-1", "Refight Ready", "WAKE")]
        [InlineData("massive-moss-charger", "Sleep", "WAKE")]
        [InlineData("broken-vessel", "Waiting", "BATTLE START")]
        public void Replica_without_a_running_wait_blocks_contact_and_received_damage_until_release(string id, string state, string evt)
        {
            var test = new Client(id, install: false, state: state, eventName: evt);
            var damage = 0;
            var child = new GameObject("Contact", test.Boss.scene) { Health = test.Boss.Health };
            test.Slash(); test.Hit();
            On.HealthManager.Hit(test.Boss.Health, () => damage++);
            On.HealthManager.Extra(test.Boss.Health, () => damage++);
            On.HeroController.Hit(child, () => damage++);
            Assert.Equal(0, damage); Assert.Equal(0, test.Damage); Assert.Empty(test.Arrivals);
            On.HeroController.Hit(new GameObject("Unrelated hazard", test.Boss.scene), () => damage++);
            Assert.Equal(1, damage);
            test.Receive(new BarrierReleasePacket { FightId = id });
            test.Hit(); On.HealthManager.Hit(test.Boss.Health, () => damage++);
            On.HeroController.Hit(child, () => damage++);
            Assert.Equal(1, test.Damage); Assert.Equal(3, damage);
        }
        [Theory]
        [InlineData("gruz-mother", true)]
        [InlineData("gruz-mother", false)]
        [InlineData("vengefly-king", true)]
        [InlineData("flukemarm", true)]
        public void Real_nail_contact_confirms_without_the_DamageEnemies_dispatch(string id, bool install)
        {
            var test = new Client(id, install: install);
            test.Slash(); test.Slash();
            Assert.Single(test.Arrivals); Assert.Equal(id, test.ClientBarrier.WaitingAt);
            Assert.Equal(0, test.Damage); Assert.Equal(0, test.Wakes);
            test.Receive(new BarrierReleasePacket { FightId = id });
            test.Slash(); Assert.Equal(1, test.Damage);
        }

        [Fact]
        public void A_remote_slash_does_not_confirm_the_local_player()
        {
            var test = new Client("gruz-mother");
            test.Slash(local: false);
            Assert.Empty(test.Arrivals); Assert.Null(test.ClientBarrier.WaitingAt);
        }

        [Fact]
        public void Offline_nail_contact_keeps_native_behaviour()
        {
            var test = new Client("gruz-mother", connected: false);
            test.Slash(); Assert.Equal(1, test.Damage); Assert.Empty(test.Arrivals);
        }

        [Theory]
        [InlineData("gruz-mother")]
        [InlineData("vengefly-king")]
        [InlineData("flukemarm")]
        public void Local_hit_confirms_once_before_damage_and_wake_and_server_release_starts_the_body(string id)
        {
            var test = new Client(id);
            test.Hit(); test.Hit();
            Assert.Single(test.Arrivals);
            Assert.Equal(id, test.ClientBarrier.WaitingAt);
            Assert.Equal(0, test.Wakes); Assert.Equal(0, test.Damage);
            var healthDamage = 0;
            On.HealthManager.Hit(test.Boss.Health, () => healthDamage++);
            On.HealthManager.Extra(test.Boss.Health, () => healthDamage++);
            Assert.Equal(0, healthDamage);
            test.Receive(new BarrierReleasePacket { FightId = id });
            Assert.Null(test.ClientBarrier.WaitingAt);
            Assert.True(test.Wakes > 0);
            test.Hit(); Assert.Equal(1, test.Damage);
            On.HealthManager.Extra(test.Boss.Health, () => healthDamage++);
            Assert.Equal(1, healthDamage);
        }

        [Theory]
        [InlineData("gruz-mother")]
        [InlineData("vengefly-king")]
        [InlineData("flukemarm")]
        public void Room_presence_and_an_AI_event_do_not_confirm_a_local_hit(string id)
        {
            var test = new Client(id);
            test.Receive(new BarrierStatusPacket { FightId = id, Waiting = 1, Required = 2, HasPoint = true });
            test.ClientBarrier.Tick(false);
            Assert.Empty(test.Arrivals); Assert.Null(test.ClientBarrier.WaitingAt);
            test.StartMachine.SendEvent(test.Start.Event);
            Assert.Empty(test.Arrivals); Assert.Equal(0, test.Wakes);
            test.Hit(); Assert.Single(test.Arrivals);
        }

        [Theory]
        [InlineData("Idle")]
        [InlineData("Play Idle")]
        public void Flukemarms_passive_alert_does_not_confirm_a_local_attack(string state)
        {
            var test = new Client("flukemarm", state: state, eventName: "ALERT");
            test.StartMachine.SendEvent("ALERT");
            Assert.Empty(test.Arrivals); Assert.Equal(0, test.Wakes);
        }

        [Theory]
        [InlineData("broken-vessel", "Waiting", "BATTLE START")]
        public void Room_presence_waits_for_voluntary_approach_then_walks_to_the_waiting_knight(string id, string state, string eventName)
        {
            var test = new Client(id, state: state, eventName: eventName);
            test.Receive(new BarrierStatusPacket { FightId = id, Waiting = 1, Required = 2, HasPoint = true, X = 20f, Y = 0f });
            test.ClientBarrier.Tick(false);
            Assert.Empty(test.Arrivals); Assert.True(HeroController.instance.acceptingInput);
            Assert.Equal(0f, HeroController.instance.transform.position.x);
            HeroController.instance.transform.position = new Vector2(18f, 0f);
            test.ClientBarrier.Tick(false);
            Assert.Single(test.Arrivals); Assert.Equal(0, test.Wakes);
            // A gate can stand between the edge of the area and the waiting knight; arriving means standing beside it.
            Assert.Equal(20f, HeroController.instance.transform.position.x);
            Assert.True(PlayerData.instance.GetBool("isInvincible"));
            test.Receive(new BarrierReleasePacket { FightId = id });
            Assert.False(PlayerData.instance.GetBool("isInvincible"));
        }

        [Fact]
        public void A_hit_on_a_replica_without_a_running_FSM_still_confirms_only_its_local_player()
        {
            var test = new Client("gruz-mother", install: false);
            test.Hit(); Assert.Single(test.Arrivals); Assert.Equal(0, test.Damage);
            Assert.Equal(0, test.Wakes);
        }

        [Fact]
        public void Release_does_not_run_disabled_replica_AI_or_inactive_HKMP_originals()
        {
            var replica = new Client("gruz-mother"); replica.StartMachine.enabled = false;
            replica.Hit(); replica.Receive(new BarrierReleasePacket { FightId = replica.Fight.Id });
            Assert.Equal(0, replica.Wakes);
            var inactive = new Client("gruz-mother"); inactive.Boss.activeInHierarchy = false;
            inactive.Receive(new BarrierReleasePacket { FightId = inactive.Fight.Id });
            Assert.Equal(0, inactive.Wakes);
        }

        [Fact]
        public void A_host_that_did_not_receive_the_first_hit_can_wake_after_authoritative_release()
        {
            var test = new Client("gruz-mother");
            test.Receive(new BarrierReleasePacket { FightId = test.Fight.Id });
            Assert.True(test.Wakes > 0); Assert.Empty(test.Arrivals);
        }

        [Fact]
        public void Cancellation_does_not_turn_a_status_or_repeated_hit_into_another_arrival()
        {
            var test = new Client("gruz-mother");
            test.Hit(); test.ClientBarrier.Tick(true); test.Hit();
            test.Receive(new BarrierStatusPacket { FightId = test.Fight.Id, Waiting = 1, Required = 2 });
            test.ClientBarrier.Tick(false);
            Assert.Single(test.Arrivals); Assert.Null(test.ClientBarrier.WaitingAt);
            Assert.Equal(0, test.Wakes); Assert.Equal(0, test.Damage);
            HeroController.instance.transform.position = new Vector2 { x = 10 };
            test.ClientBarrier.Tick(false); test.Hit(); Assert.Equal(2, test.Arrivals.Count());
        }

        [Fact]
        public void Offline_hits_keep_the_native_damage_path()
        {
            var test = new Client("gruz-mother", connected: false);
            test.Hit(); Assert.Equal(1, test.Damage); Assert.Empty(test.Arrivals);
        }

        [Theory]
        [InlineData("mantis-lords", "Can Talk?")]
        [InlineData("xero", "To Fight")]
        [InlineData("gorb", "To Fight")]
        [InlineData("elder-hu", "To Fight")]
        [InlineData("no-eyes", "To Fight")]
        [InlineData("marmu", "To Fight")]
        [InlineData("galien", "To Fight")]
        [InlineData("markoth", "To Fight")]
        public void Presence_does_not_replace_a_local_challenge_or_dream_nail(string id, string state)
        {
            var test = new Client(id, state: state);
            test.Receive(new BarrierStatusPacket { FightId = id, Waiting = 1, Required = 2, HasPoint = true });
            test.ClientBarrier.Tick(false); Assert.Empty(test.Arrivals);
            test.StartMachine.SendEvent(test.Start.Event);
            Assert.Single(test.Arrivals); Assert.Equal(0, test.Wakes);
            test.Receive(new BarrierReleasePacket { FightId = id }); Assert.Equal(1, test.Wakes);
        }

        [Theory]
        [InlineData("xero")]
        [InlineData("gorb")]
        [InlineData("elder-hu")]
        [InlineData("no-eyes")]
        [InlineData("marmu")]
        [InlineData("galien")]
        [InlineData("markoth")]
        public void Dream_dialogue_cleanup_never_confirms_a_player(string id)
        {
            var test = new Client(id, state: "Box Down Yes");
            test.StartMachine.SendEvent("FINISHED");
            Assert.Empty(test.Arrivals); Assert.Equal("End", test.StartMachine.ActiveStateName);
            Assert.Equal(0, test.Wakes);
        }

        internal sealed class Client
        {
            public readonly BossFight Fight;
            public readonly BarrierClient ClientBarrier;
            public readonly GameObject Boss;
            public readonly PlayMakerFSM StartMachine;
            public readonly FightStart Start;
            public int Wakes, Damage;
            private readonly List<IPacketData> _sent = new List<IPacketData>();
            private readonly Dictionary<Type, Delegate> _handlers = new Dictionary<Type, Delegate>();
            public IEnumerable<BarrierUpdatePacket> Arrivals => _sent.OfType<BarrierUpdatePacket>().Where(p => p.Waiting && !p.Query);
            public IEnumerable<IPacketData> Sent => _sent;

            public Client(string id, bool install = true, bool connected = true, string state = null, string eventName = null)
            {
                On.HealthManager.Reset();
                Fight = JsonConvert.DeserializeObject<BossFight>(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Bosses", id + ".json")));
                var scene = new Scene(Fight.Scenes.Last()); SceneManager.Current = scene;
                HeroController.instance = new HeroController { gameObject = new GameObject("Knight", scene) };
                PlayerData.instance.SetBool("isInvincible", false);
                Start = Fight.Starts.First(s => (state == null ? Fight.Bosses.Contains(s.Object) : s.FromState == state)
                    && (eventName == null || s.Event == eventName));
                Boss = new GameObject(Start.Object, scene);
                Boss.Health = new HealthManager { gameObject = Boss };
                StartMachine = new PlayMakerFSM(Boss, Start.Fsm);
                var from = new FsmState(StartMachine.Fsm) { Name = Start.FromState };
                var wake = new FsmState(StartMachine.Fsm) { Name = "Native Start", Actions = new FsmStateAction[] { new Run(() => Wakes++) } };
                var cleanup = new FsmState(StartMachine.Fsm) { Name = Start.RearmState ?? "End" };
                from.Transitions = new[] { new FsmTransition { FsmEvent = FsmEvent.GetFsmEvent(Start.Event), ToState = wake.Name, ToFsmState = wake } };
                StartMachine.Fsm.States = new[] { from, wake, cleanup };
                var starts = new FightStarts(new BossCatalog(new[] { Fight }), new Log());
                var sender = Proxy<IClientAddonNetworkSender<PacketId>>.Create(call =>
                {
                    if (call.Args.Length > 1 && call.Args[1] is IPacketData p) _sent.Add(p); return null;
                });
                var receiver = Proxy<IClientAddonNetworkReceiver<PacketId>>.Create(call =>
                {
                    _handlers[call.MethodBase.GetGenericArguments()[0]] = (Delegate)call.Args[1]; return null;
                });
                ClientBarrier = new BarrierClient(starts, new Indicator(), sender, Proxy<IClientManager>.Create(_ => null),
                    Proxy<INetClient>.Create(call => call.MethodName == "get_IsConnected" ? (object)connected : null), () => 2, new Log());
                ClientBarrier.Register(receiver);
                if (install) StartMachine.SetState(from.Name);
            }
            public void Hit() => ((Action<Action<DamageEnemies, GameObject>, DamageEnemies, GameObject>)MonoMod.RuntimeDetour.Hook.Damage)
                ((_, __) => Damage++, new DamageEnemies(), Boss);
            public void Slash(bool local = true)
            {
                var source = new GameObject("Slash", Boss.scene) { Hero = local ? HeroController.instance : null };
                var hook = MonoMod.RuntimeDetour.Hook.Slash as Action<Action<NailSlash, Collider2D>, NailSlash, Collider2D>;
                Action<NailSlash, Collider2D> original = (_, __) => Damage++;
                var slash = new NailSlash { gameObject = source };
                var collider = new Collider2D { gameObject = Boss };
                if (hook == null) original(slash, collider); else hook(original, slash, collider);
            }
            public void Receive(IPacketData packet) => _handlers[packet.GetType()].DynamicInvoke(packet);
        }
        private sealed class Indicator : IWaitingIndicator
        {
            public void Show(int waiting, int required) { }
            public void Countdown(float seconds) { }
            public void FightStarting() { }
            public void Hide() { }
        }
        private sealed class Run : FsmStateAction
        {
            private readonly Action _run; public Run(Action run) { _run = run; }
            public override void OnEnter() => _run();
        }
        private sealed class Log : ILog
        {
            public void Debug(string message) { }
            public void Info(string message) { }
            public void Warn(string message) { }
            public void Error(string message) { }
        }
        private sealed class Proxy<T> : RealProxy
        {
            private readonly Func<IMethodCallMessage, object> _handle;
            private Proxy(Func<IMethodCallMessage, object> handle) : base(typeof(T)) { _handle = handle; }
            public static T Create(Func<IMethodCallMessage, object> handle) => (T)new Proxy<T>(handle).GetTransparentProxy();
            public override IMessage Invoke(IMessage message)
            {
                var call = (IMethodCallMessage)message;
                try { return new ReturnMessage(_handle(call), null, 0, call.LogicalCallContext, call); }
                catch (Exception error) { return new ReturnMessage(error, call); }
            }
        }
    }
}
