using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Currency;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Currency
{
    public sealed class WalletService
    {
        // How long a dropped player's receipts and reserved payment wait for that player to resume.
        private static readonly TimeSpan Grace = TimeSpan.FromSeconds(30);
        private readonly IServerManager _manager;
        private readonly IServerAddonNetworkSender<PacketId> _sender;
        private readonly ILog _log;
        private readonly HashSet<ushort> _connected = new HashSet<ushort>();
        private readonly Dictionary<ushort, WalletHelloPacket> _hellos = new Dictionary<ushort, WalletHelloPacket>();
        private readonly Dictionary<ulong, DateTime> _departed = new Dictionary<ulong, DateTime>();
        private WalletLedger _ledger;
        private ushort _owner;
        private uint _revision;

        public WalletService(IServerManager manager, IServerAddonNetworkSender<PacketId> sender, ILog log)
        {
            _manager = manager;
            _sender = sender;
            _log = log;
        }

        public void Register(IServerAddonNetworkReceiver<PacketId> receiver)
        {
            foreach (var player in _manager.Players) Connected(player.Id);
            _manager.PlayerConnectEvent += player => Connected(player.Id);
            _manager.PlayerDisconnectEvent += player => Disconnected(player.Id);
            receiver.RegisterPacketHandler<WalletHelloPacket>(PacketId.WalletHello, Hello);
            receiver.RegisterPacketHandler<WalletRequestPacket>(PacketId.WalletRequest, Apply);
        }

        private void Connected(ushort id)
        {
            // A server restarted in the same process does not report the previous session's departures.
            // Without this, the old players would keep the previous wallet alive and receive its updates.
            var current = new HashSet<ushort>(_manager.Players.Select(player => player.Id));
            foreach (var stale in _connected.Where(known => !current.Contains(known)).ToArray()) Disconnected(stale);
            if (_connected.Count == 0) _owner = id;
            _connected.Add(id);
        }

        private void Disconnected(ushort id)
        {
            _connected.Remove(id);
            // A dropped client keeps its pending requests and held payment, and resends them when it resumes.
            // Refunding or forgetting here would let a delayed death or purchase take effect twice or for free.
            if (_hellos.TryGetValue(id, out var left)) _departed[Key(id, left)] = DateTime.UtcNow;
            _hellos.Remove(id);
            if (_connected.Count == 0)
            {
                _ledger = null;
                _revision = 0;
                _departed.Clear();
                return;
            }

            // An owner that leaves before seeding would leave everyone else waiting for a wallet that never comes.
            if (_ledger == null && id == _owner)
            {
                _owner = _connected.Min();
                _log.Warn($"Wallet owner left before sending its save; player {_owner} seeds the wallet instead.");
                if (_hellos.TryGetValue(_owner, out var hello)) Seed(hello);
            }
        }

        private void Hello(ushort id, WalletHelloPacket packet)
        {
            if (!_connected.Contains(id)) return;
            _hellos[id] = packet;
            _departed.Remove(Key(id, packet));
            Expire();
            _ledger?.Adopt(Key(id, packet), packet.Completed);
            // Hosting loads the chosen save before its client connects. Later clients must never seed the wallet.
            if (_ledger == null && id == _owner) Seed(packet);
            else SendTo(id);
        }

        private void Seed(WalletHelloPacket packet)
        {
            _ledger = new WalletLedger(new SharedWallet(packet.Geo, packet.Essence, packet.SpentEssence, packet.Bank));
            foreach (var pair in _hellos) _ledger.Adopt(Key(pair.Key, pair.Value), pair.Value.Completed);
            _revision++;
            foreach (var player in _hellos.Keys.ToArray()) SendTo(player);
            _log.Info($"Shared wallet initialized: {packet.Geo} Geo, {packet.Essence} essence.");
        }

        private void Apply(ushort id, WalletRequestPacket packet)
        {
            if (_ledger == null || !_hellos.TryGetValue(id, out var hello)) return;
            Expire();
            var key = Key(id, hello);
            var previous = _ledger.Receipt(key).Sequence;
            var receipt = _ledger.Apply(key, packet.Sequence, packet.Operation, packet.Currency, packet.Amount, _connected.Count);
            if (receipt.Sequence == previous)
            {
                SendTo(id);
                return;
            }

            _revision++;
            _log.Debug($"Wallet player {id}, request {packet.Sequence}: {packet.Operation} {packet.Currency} {packet.Amount}, accepted {receipt.Accepted}.");
            foreach (var player in _hellos.Keys.ToArray()) SendTo(player);
        }

        // Players that did not come back in time lose their place: the reservation returns to the wallet.
        private void Expire()
        {
            if (_ledger == null) return;
            var refunded = false;
            foreach (var gone in _departed.Where(entry => DateTime.UtcNow - entry.Value > Grace).Select(entry => entry.Key).ToArray())
            {
                _departed.Remove(gone);
                refunded |= _ledger.CancelPayment(gone);
                _ledger.Forget(gone);
            }

            if (!refunded) return;
            _revision++;
            foreach (var player in _hellos.Keys.ToArray()) SendTo(player);
        }

        // Clients without an identity are still told apart by their connection.
        private static ulong Key(ushort id, WalletHelloPacket hello) => hello.Identity != 0 ? hello.Identity : (1UL << 63) | id;

        private void SendTo(ushort id)
        {
            if (_ledger == null || !_hellos.TryGetValue(id, out var hello)) return;
            var receipt = _ledger.Receipt(Key(id, hello));
            var balances = _ledger.Balances;
            try
            {
                _sender.SendSingleData(PacketId.WalletState, new WalletStatePacket
                {
                    Revision = _revision,
                    Acknowledged = receipt.Sequence,
                    Accepted = receipt.Accepted,
                    Result = receipt.Amount,
                    Geo = balances[CurrencyKind.Geo],
                    Essence = balances[CurrencyKind.Essence],
                    SpentEssence = balances[CurrencyKind.SpentEssence],
                    Bank = balances[CurrencyKind.Bank],
                }, id);
            }
            catch (System.InvalidOperationException)
            {
                // A player leaving in the meantime must not stop the others, and the requester, from getting their answer.
                _log.Warn($"Wallet state not sent to player {id}: no longer connected.");
            }
        }

        internal bool AddEnemyGeo(int amount)
        {
            if (_ledger == null) return false;
            _ledger.Balances.Change(CurrencyKind.Geo, amount);
            _revision++;
            foreach (var player in _hellos.Keys.ToArray()) SendTo(player);
            return true;
        }

        internal bool Ready => _ledger != null;
    }
}
