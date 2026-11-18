using System.Collections.Generic;

namespace Sincroniza.Core.Currency
{
    public sealed class WalletLedger
    {
        private readonly Dictionary<ulong, WalletReceipt> _receipts = new Dictionary<ulong, WalletReceipt>();
        private readonly Dictionary<ulong, Payment> _payments = new Dictionary<ulong, Payment>();

        public WalletLedger(SharedWallet balances) { Balances = balances; }

        public SharedWallet Balances { get; }

        public WalletReceipt Receipt(ulong player) => _receipts.TryGetValue(player, out var receipt) ? receipt : default;

        public WalletReceipt Apply(ulong player, uint sequence, WalletOperation operation, CurrencyKind currency, int amount, int players)
        {
            var previous = Receipt(player);
            // A client keeps one request in flight, so a gap is a malformed request, not a missing operation to skip.
            if (sequence != previous.Sequence + 1) return previous;
            var accepted = false;
            var result = 0;
            switch (operation)
            {
                case WalletOperation.Change:
                    if (currency <= CurrencyKind.Bank) { Balances.Change(currency, amount); accepted = true; }
                    break;
                case WalletOperation.Spend:
                    accepted = Reserve(player, CurrencyKind.Geo, null, amount);
                    break;
                case WalletOperation.Deposit:
                    accepted = Reserve(player, CurrencyKind.Geo, CurrencyKind.Bank, amount);
                    break;
                case WalletOperation.Withdraw:
                    accepted = Reserve(player, CurrencyKind.Bank, CurrencyKind.Geo, amount);
                    break;
                case WalletOperation.Death:
                    if (players > 0) { result = Balances.Die(players); accepted = true; }
                    break;
                case WalletOperation.CompletePayment:
                    accepted = FinishPayment(player, true);
                    break;
                case WalletOperation.CancelPayment:
                    accepted = CancelPayment(player);
                    break;
            }

            var receipt = new WalletReceipt(sequence, accepted, result);
            _receipts[player] = receipt;
            return receipt;
        }

        public void Forget(ulong player) => _receipts.Remove(player);

        // A client that kept its numbering from an earlier session continues from it here.
        public void Adopt(ulong player, uint completed)
        {
            if (!_receipts.ContainsKey(player)) _receipts[player] = new WalletReceipt(completed, true, 0);
        }

        public bool CancelPayment(ulong player) => FinishPayment(player, false);

        private bool Reserve(ulong player, CurrencyKind source, CurrencyKind? destination, int amount)
        {
            // The menu can close while its reply is travelling. Keep the debit refundable until native effects run.
            if (_payments.ContainsKey(player)) return false;
            var limit = destination == CurrencyKind.Geo ? SharedWallet.GeoLimit : int.MaxValue;
            if (destination.HasValue && (long)Balances[destination.Value] + amount > limit) return false;
            if (!Balances.Take(source, amount)) return false;
            _payments[player] = new Payment(source, destination, amount);
            return true;
        }

        private bool FinishPayment(ulong player, bool complete)
        {
            if (!_payments.TryGetValue(player, out var payment)) return false;
            _payments.Remove(player);
            var credit = complete ? payment.Destination : payment.Source;
            if (credit.HasValue) Balances.Change(credit.Value, payment.Amount);
            return true;
        }

        private sealed class Payment
        {
            public Payment(CurrencyKind source, CurrencyKind? destination, int amount)
            {
                Source = source; Destination = destination; Amount = amount;
            }
            public CurrencyKind Source { get; }
            public CurrencyKind? Destination { get; }
            public int Amount { get; }
        }
    }

    public readonly struct WalletReceipt
    {
        public WalletReceipt(uint sequence, bool accepted, int amount)
        {
            Sequence = sequence;
            Accepted = accepted;
            Amount = amount;
        }

        public uint Sequence { get; }
        public bool Accepted { get; }
        public int Amount { get; }
    }
}
