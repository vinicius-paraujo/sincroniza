using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Sincroniza.Client.Currency
{
    public sealed class EnemyCoinClient : MonoBehaviour
    {
        private readonly Dictionary<uint, EnemyCoinView> _pending = new Dictionary<uint, EnemyCoinView>();
        private readonly Dictionary<uint, EnemyCoinView> _views = new Dictionary<uint, EnemyCoinView>();
        private readonly Dictionary<uint, EnemyCoinPacket> _waiting = new Dictionary<uint, EnemyCoinPacket>();
        private readonly HashSet<uint> _seen = new HashSet<uint>();
        private readonly HashSet<uint> _collected = new HashSet<uint>();
        private readonly Dictionary<int, GeoControl> _prefabs = new Dictionary<int, GeoControl>();
        private IClientAddonNetworkSender<PacketId> _sender;
        private INetClient _network;
        private WalletClient _wallet;
        private ILog _log;
        private Type _replicaType;
        private uint _token;
        private Drop _drop;
        private EnemyCoinView _pickup;

        private bool Connected => _network.IsConnected && _wallet.Ready;

        public static void Attach(IClientManager manager, INetClient network, IClientAddonNetworkSender<PacketId> sender,
            IClientAddonNetworkReceiver<PacketId> receiver, WalletClient wallet, ILog log)
        {
            var host = new GameObject("Sincroniza Enemy Coins");
            DontDestroyOnLoad(host);
            var client = host.AddComponent<EnemyCoinClient>();
            client._network = network; client._sender = sender; client._wallet = wallet; client._log = log;
            // HKMP adds this component only to the visual replica, including enemies spawned during a fight.
            client._replicaType = typeof(ClientAddon).Assembly.GetType("Hkmp.Fsm.PositionInterpolation");
            if (client._replicaType == null)
            {
                log.Error("Shared enemy coins unavailable: HKMP's replica marker was not found.");
                Destroy(host);
                return;
            }
            client.Register(manager, receiver);
        }

        private void Register(IClientManager manager, IClientAddonNetworkReceiver<PacketId> receiver)
        {
            On.HealthManager.Die += EnemyDied;
            On.GeoControl.OnEnable += CoinEnabled;
            On.GeoControl.OnTriggerEnter2D += CoinTouched;
            On.HeroController.AddGeo += AddGeo;
            receiver.RegisterPacketHandler<EnemyCoinPacket>(PacketId.EnemyCoinSpawn, Spawned);
            receiver.RegisterPacketHandler<EnemyCoinIdPacket>(PacketId.EnemyCoinCollected, packet =>
            {
                _collected.Add(packet.Id);
                _waiting.Remove(packet.Id);
                if (_views.TryGetValue(packet.Id, out var view)) { view.Remove(); _views.Remove(packet.Id); }
            });
            manager.DisconnectEvent += () =>
            {
                // A disconnected game resumes native pickups with the coins that are still on its screen.
                foreach (var view in _views.Values.Concat(_pending.Values))
                {
                    if (view.Current) view.Control.GetComponent<EnemyCoinBody>().View = null;
                }
                _pending.Clear(); _views.Clear(); _waiting.Clear(); _seen.Clear(); _collected.Clear();
            };
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (previous, _) =>
            {
                foreach (var pair in _views.Where(pair => pair.Value.Scene == previous.name).ToArray())
                {
                    pair.Value.Remove(); _views.Remove(pair.Key); _seen.Remove(pair.Key);
                }
            };
        }

        private void EnemyDied(On.HealthManager.orig_Die original, HealthManager enemy, float? direction, AttackTypes attack, bool ignoreEvasion)
        {
            if (!Connected) { original(enemy, direction, attack, ignoreEvasion); return; }
            var previous = _drop;
            var capture = new Drop { Replica = enemy.GetComponent(_replicaType) != null };
            _drop = capture;
            try { original(enemy, direction, attack, ignoreEvasion); }
            finally
            {
                _drop = previous;
                foreach (var coin in capture.Coins)
                {
                    try { Publish(coin); }
                    catch (Exception error) { _log.Error($"Could not publish enemy coin: {error}"); }
                }
            }
        }

        private void CoinEnabled(On.GeoControl.orig_OnEnable original, GeoControl coin)
        {
            original(coin);
            var body = coin.GetComponent<EnemyCoinBody>();
            if (body != null) body.View = null;
            if (_drop == null || !Connected) return;
            if (_drop.Replica) { coin.Disable(0); return; }
            var view = new EnemyCoinView { Control = coin, Scene = ActiveScene(), Token = ++_token };
            Bind(view);
            _pending.Add(view.Token, view);
            _drop.Coins.Add(view);
        }

        private void Publish(EnemyCoinView view)
        {
            if (!view.Current) return;
            var control = view.Control;
            var position = control.transform.position;
            var velocity = control.GetComponent<Rigidbody2D>().velocity;
            _sender.SendSingleData(PacketId.EnemyCoinSpawn, new EnemyCoinPacket
            {
                Token = view.Token,
                Scene = view.Scene,
                Value = control.sizes[control.type].value,
                X = position.x,
                Y = position.y,
                VelocityX = velocity.x,
                VelocityY = velocity.y,
            });
        }

        private void CoinTouched(On.GeoControl.orig_OnTriggerEnter2D original, GeoControl control, Collider2D collision)
        {
            var previous = _pickup;
            _pickup = Connected && collision.CompareTag("HeroBox") ? control.GetComponent<EnemyCoinBody>()?.View : null;
            try { original(control, collision); }
            finally { _pickup = previous; }
        }

        private void AddGeo(On.HeroController.orig_AddGeo original, HeroController hero, int amount)
        {
            if (_pickup == null || !Connected) { original(hero, amount); return; }
            // Native pickup effects continue, while the server awards the denomination stored at spawn.
            _pickup.Picked = true;
            if (_pickup.Id != 0) Claim(_pickup.Id);
        }

        private void Claim(uint id) => _sender.SendSingleData(PacketId.EnemyCoinCollect, new EnemyCoinIdPacket { Id = id });

        private void Spawned(EnemyCoinPacket packet)
        {
            if (!_seen.Add(packet.Id)) return;
            if (packet.Local && _pending.TryGetValue(packet.Token, out var native))
            {
                _pending.Remove(packet.Token);
                native.Id = packet.Id;
                if (_collected.Contains(packet.Id)) { native.Remove(); return; }
                if (native.Picked) Claim(packet.Id);
                else _views.Add(packet.Id, native);
                return;
            }
            if (!_collected.Contains(packet.Id)) _waiting[packet.Id] = packet;
        }

        private void Update()
        {
            if (!Connected || HeroController.instance == null || HeroController.instance.cState.transitioning) return;
            foreach (var packet in _waiting.Values.Where(packet => packet.Scene == ActiveScene()).ToArray())
            {
                if (!SpawnReplica(packet)) continue;
                _waiting.Remove(packet.Id);
            }
        }

        private bool SpawnReplica(EnemyCoinPacket packet)
        {
            if (!_prefabs.TryGetValue(packet.Value, out var prefab) || prefab == null)
            {
                prefab = Resources.FindObjectsOfTypeAll<GeoControl>().FirstOrDefault(control => control.sizes[control.type].value == packet.Value);
                if (prefab == null) return false;
                _prefabs[packet.Value] = prefab;
            }
            try
            {
                var coin = Object.Instantiate(prefab, new Vector3(packet.X, packet.Y, 0), Quaternion.identity);
                coin.gameObject.SetActive(true);
                coin.GetComponent<Rigidbody2D>().velocity = new Vector2(packet.VelocityX, packet.VelocityY);
                var view = new EnemyCoinView { Control = coin, Id = packet.Id, Scene = packet.Scene };
                Bind(view);
                _views.Add(view.Id, view);
                return true;
            }
            catch (Exception error)
            {
                _log.Error($"Could not instantiate enemy coin {packet.Id}: {error}");
                return false;
            }
        }

        private static void Bind(EnemyCoinView view)
        {
            var body = view.Control.GetComponent<EnemyCoinBody>() ?? view.Control.gameObject.AddComponent<EnemyCoinBody>();
            body.View = view;
        }

        private static string ActiveScene() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        private sealed class Drop
        {
            internal bool Replica;
            internal readonly List<EnemyCoinView> Coins = new List<EnemyCoinView>();
        }
    }
}
