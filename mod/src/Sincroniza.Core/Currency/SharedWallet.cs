using System;

namespace Sincroniza.Core.Currency
{
    public sealed class SharedWallet
    {
        public const int GeoLimit = 9999999;
        private readonly int[] _balances;

        public SharedWallet(int geo, int essence, int spentEssence, int bank)
        {
            _balances = new[] { Clamp(geo, GeoLimit), Clamp(essence), Clamp(spentEssence), Clamp(bank) };
        }

        public int this[CurrencyKind kind] => _balances[(int)kind];

        public void Change(CurrencyKind kind, int amount)
        {
            _balances[(int)kind] = Clamp((long)this[kind] + amount, kind == CurrencyKind.Geo ? GeoLimit : int.MaxValue);
        }

        public bool Take(CurrencyKind currency, int amount)
        {
            if (amount < 0 || amount > this[currency]) return false;
            Change(currency, -amount);
            return true;
        }

        public int Die(int players)
        {
            if (players < 1) throw new ArgumentOutOfRangeException(nameof(players));
            // Geo has no fractions; leaving the remainder in the wallet never takes more than the player's share.
            var loss = this[CurrencyKind.Geo] / players;
            Change(CurrencyKind.Geo, -loss);
            return loss;
        }

        private static int Clamp(long value, int limit = int.MaxValue) => (int)Math.Max(0, Math.Min(limit, value));
    }
}
