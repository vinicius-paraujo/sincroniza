using System.Collections.Generic;

namespace Sincroniza.Core.Currency
{
    public sealed class WalletReplica
    {
        private readonly Queue<PendingWalletRequest> _pending = new Queue<PendingWalletRequest>();
        private SharedWallet _balances;
        private uint _next;
        private uint _revision;

        public bool Ready => _balances != null;
        public PendingWalletRequest First => _pending.Count == 0 ? null : _pending.Peek();
        public uint Completed => First == null ? _next : First.Sequence - 1;

        public PendingWalletRequest Enqueue(WalletOperation operation, CurrencyKind currency, int amount)
        {
            var request = new PendingWalletRequest(++_next, operation, currency, amount);
            _pending.Enqueue(request);
            return request;
        }

        public uint Receive(uint revision, uint acknowledged, SharedWallet balances)
        {
            if (!Ready || revision > _revision) { _balances = balances; _revision = revision; }
            // Receipts remain meaningful when another player's newer balance overtakes this reply.
            if (First == null || First.Sequence != acknowledged) return 0;
            return _pending.Dequeue().Sequence;
        }

        public int Balance(CurrencyKind currency)
        {
            // Keep local pickups visible until acknowledged; an unrelated snapshot must not erase them.
            long visible = _balances[currency];
            var limit = currency == CurrencyKind.Geo ? SharedWallet.GeoLimit : int.MaxValue;
            foreach (var request in _pending)
            {
                if (request.Operation == WalletOperation.Change && request.Currency == currency)
                    visible = System.Math.Max(0, System.Math.Min(limit, visible + request.Amount));
            }
            return (int)visible;
        }

        // A dropped session keeps its queue and numbering; only the server's answer about them is unknown.
        public void Suspend() { _balances = null; _revision = 0; }

        public long Pending(CurrencyKind currency)
        {
            long total = 0;
            foreach (var request in _pending)
            {
                if (request.Operation == WalletOperation.Change && request.Currency == currency) total += request.Amount;
            }
            return total;
        }

        public void Reset()
        {
            _pending.Clear(); _balances = null; _next = 0; _revision = 0;
        }
    }

    public sealed class PendingWalletRequest
    {
        public PendingWalletRequest(uint sequence, WalletOperation operation, CurrencyKind currency, int amount)
        {
            Sequence = sequence; Operation = operation; Currency = currency; Amount = amount;
        }

        public uint Sequence { get; }
        public WalletOperation Operation { get; }
        public CurrencyKind Currency { get; }
        public int Amount { get; }
    }
}
