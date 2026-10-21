using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Modding;
using Sincroniza.Core.Currency;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Client.Currency {
    public enum WalletReply { Accepted, Declined, Unavailable }

    public sealed class WalletClient {
        // Long enough for a slow connection; short enough that a death or a purchase never hangs on a silent server.
        private const float ReplySeconds = 6f;

        private readonly WalletReplica _replica = new WalletReplica();
        private readonly Dictionary<uint, Waiting> _callbacks = new Dictionary<uint, Waiting>();
        private readonly IClientAddonNetworkSender<PacketId> _sender;
        private readonly INetClient _network;
        private readonly ILog _log;
        private uint _sent;
        private bool _unavailable;

        public WalletClient(IClientAddonNetworkSender<PacketId> sender, INetClient network, ILog log) {
            _sender = sender;
            _network = network;
            _log = log;
        }

        public bool Connected => _network.IsConnected && !_unavailable;
        public bool Ready => Connected && _replica.Ready;
        public Func<string, int, bool> NativeWrite { get; set; }

        public void Register(IClientManager manager, IClientAddonNetworkReceiver<PacketId> receiver) {
            manager.ConnectEvent += Hello;
            manager.DisconnectEvent += () => {
                _replica.Reset();
                _sent = 0;
                ReleaseAll();
                _unavailable = false;
            };
            receiver.RegisterPacketHandler<WalletStatePacket>(PacketId.WalletState, Receive);
            ModHooks.SetPlayerIntHook += LocalWrite;
            WalletClock.Attach(Tick);
        }

        private void Hello() {
            _replica.Reset();
            _sent = 0;
            _unavailable = false;
            var data = PlayerData.instance;
            _sender.SendSingleData(PacketId.WalletHello, new WalletHelloPacket {
                Geo = data.geo, Essence = data.dreamOrbs, SpentEssence = data.dreamOrbsSpent, Bank = data.bankerBalance,
            });
        }

        public void Request(WalletOperation operation, int amount, Action<WalletReply, int> completed = null) {
            var request = _replica.Enqueue(operation, CurrencyKind.Geo, amount);
            if (completed != null) _callbacks[request.Sequence] = new Waiting(completed, Time.unscaledTime);
            SendNext();
        }

        // A server that never answers, or never initializes the wallet, leaves the game's own flow to run locally.
        private void Tick() {
            if (_unavailable || _callbacks.Count == 0) return;
            if (_callbacks.Values.All(waiting => Time.unscaledTime - waiting.Since < ReplySeconds)) return;
            _unavailable = true;
            _log.Error($"The server did not answer a wallet request in {ReplySeconds} s; Geo and essence stay local until reconnecting.");
            ReleaseAll();
        }

        private void ReleaseAll() {
            var waiting = _callbacks.Values.ToList();
            _callbacks.Clear();
            foreach (var entry in waiting) Invoke(entry.Completed, WalletReply.Unavailable, 0);
        }

        private int LocalWrite(string name, int value) {
            if (!Connected) return value;
            var data = PlayerData.instance;
            if (NativeWrite?.Invoke(name, value) == true) return data.GetIntInternal(name);
            if (!TryCurrency(name, out var currency)) return value;
            value = Math.Max(0, currency == CurrencyKind.Geo ? Math.Min(SharedWallet.GeoLimit, value) : value);
            var delta = (long) value - data.GetIntInternal(name);
            if (delta == 0) return value;
            var bounded = (int) Math.Max(int.MinValue, Math.Min(int.MaxValue, delta));
            _replica.Enqueue(WalletOperation.Change, currency, bounded);
            SendNext();
            return Math.Max(0, value);
        }

        private void Receive(WalletStatePacket packet) {
            if (!Connected) return;
            var completed = _replica.Receive(packet.Revision, packet.Acknowledged,
                new SharedWallet(packet.Geo, packet.Essence, packet.SpentEssence, packet.Bank));
            Apply();
            if (completed != 0 && _callbacks.TryGetValue(completed, out var waiting)) {
                _callbacks.Remove(completed);
                Invoke(waiting.Completed, packet.Accepted ? WalletReply.Accepted : WalletReply.Declined, packet.Result);
            }

            SendNext();
        }

        private void Invoke(Action<WalletReply, int> callback, WalletReply reply, int result) {
            try {
                callback(reply, result);
            } catch (Exception error) {
                _log.Error($"Native payment continuation failed: {error}");
            }
        }

        private void Apply() {
            var data = PlayerData.instance;
            var geo = _replica.Balance(CurrencyKind.Geo);
            var changedGeo = data.geo != geo;
            var changedEssence = data.dreamOrbs != _replica.Balance(CurrencyKind.Essence);
            // Internal writes bypass our hook. HKMP may still save each player's copy, but never decides the balance.
            data.geo = geo;
            data.dreamOrbs = _replica.Balance(CurrencyKind.Essence);
            data.dreamOrbsSpent = _replica.Balance(CurrencyKind.SpentEssence);
            data.bankerBalance = _replica.Balance(CurrencyKind.Bank);
            if (changedGeo) HeroController.instance?.geoCounter?.NewSceneRefresh();
            if (changedEssence) EventRegister.SendEvent("DREAM ORB COLLECT");
        }

        private void SendNext() {
            var request = _replica.First;
            if (!Ready || request == null || request.Sequence == _sent) return;
            _sent = request.Sequence;
            _sender.SendSingleData(PacketId.WalletRequest, new WalletRequestPacket {
                Sequence = request.Sequence, Operation = request.Operation, Currency = request.Currency, Amount = request.Amount,
            });
            _log.Debug($"Wallet request {_sent}: {request.Operation} {request.Currency} {request.Amount}.");
        }

        private static bool TryCurrency(string name, out CurrencyKind kind) {
            switch (name) {
                case nameof(PlayerData.geo): kind = CurrencyKind.Geo; return true;
                case nameof(PlayerData.dreamOrbs): kind = CurrencyKind.Essence; return true;
                case nameof(PlayerData.dreamOrbsSpent): kind = CurrencyKind.SpentEssence; return true;
                case nameof(PlayerData.bankerBalance): kind = CurrencyKind.Bank; return true;
                default: kind = default; return false;
            }
        }

        private sealed class Waiting {
            public Waiting(Action<WalletReply, int> completed, float since) {
                Completed = completed;
                Since = since;
            }

            public Action<WalletReply, int> Completed { get; }
            public float Since { get; }
        }
    }

    // Unity's frame loop for a class that is not itself attached to a game object.
    internal sealed class WalletClock : MonoBehaviour {
        private Action _tick;

        public static void Attach(Action tick) {
            var host = new GameObject("Sincroniza Wallet Clock");
            DontDestroyOnLoad(host);
            host.AddComponent<WalletClock>()._tick = tick;
        }

        private void Update() => _tick?.Invoke();
    }
}
