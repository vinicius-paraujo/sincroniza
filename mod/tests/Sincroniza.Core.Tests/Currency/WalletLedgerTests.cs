using Sincroniza.Core.Currency;
using Xunit;

namespace Sincroniza.Core.Tests.Currency
{
    public class WalletLedgerTests
    {
        private static WalletLedger Wallet(int geo = 100, int bank = 0) => new WalletLedger(new SharedWallet(geo, 20, 0, bank));

        [Fact]
        public void Gains_from_different_players_are_added_instead_of_overwriting_each_other()
        {
            var wallet = Wallet();
            wallet.Apply(1, 1, WalletOperation.Change, CurrencyKind.Geo, 5, 2);
            wallet.Apply(2, 1, WalletOperation.Change, CurrencyKind.Geo, 7, 2);
            Assert.Equal(112, wallet.Balances[CurrencyKind.Geo]);
        }

        [Fact]
        public void Only_one_competing_purchase_can_spend_the_remaining_money()
        {
            var wallet = Wallet();
            Assert.True(wallet.Apply(1, 1, WalletOperation.Spend, CurrencyKind.Geo, 80, 2).Accepted);
            Assert.False(wallet.Apply(2, 1, WalletOperation.Spend, CurrencyKind.Geo, 80, 2).Accepted);
            Assert.Equal(20, wallet.Balances[CurrencyKind.Geo]);
        }

        [Fact]
        public void A_duplicate_death_does_not_withdraw_another_share()
        {
            var wallet = Wallet();
            var first = wallet.Apply(1, 1, WalletOperation.Death, CurrencyKind.Geo, 0, 2);
            var duplicate = wallet.Apply(1, 1, WalletOperation.Death, CurrencyKind.Geo, 0, 2);
            Assert.Equal(50, first.Amount);
            Assert.Equal(first.Amount, duplicate.Amount);
            Assert.Equal(50, wallet.Balances[CurrencyKind.Geo]);
        }

        [Theory]
        [InlineData(100, 3, 33, 67)]
        [InlineData(2, 3, 0, 2)]
        [InlineData(100, 1, 100, 0)]
        public void Death_uses_connected_players_and_keeps_the_remainder(int geo, int players, int loss, int remaining)
        {
            var wallet = Wallet(geo);
            Assert.Equal(loss, wallet.Apply(1, 1, WalletOperation.Death, CurrencyKind.Geo, 0, players).Amount);
            Assert.Equal(remaining, wallet.Balances[CurrencyKind.Geo]);
            Assert.Equal(20, wallet.Balances[CurrencyKind.Essence]);
        }

        [Fact]
        public void Consecutive_deaths_use_the_balance_remaining_after_each_death()
        {
            var wallet = Wallet();
            Assert.Equal(50, wallet.Apply(1, 1, WalletOperation.Death, CurrencyKind.Geo, 0, 2).Amount);
            Assert.Equal(25, wallet.Apply(2, 1, WalletOperation.Death, CurrencyKind.Geo, 0, 2).Amount);
            wallet.Apply(1, 2, WalletOperation.Change, CurrencyKind.Geo, 50, 2);
            Assert.Equal(75, wallet.Balances[CurrencyKind.Geo]);
        }

        [Fact]
        public void A_third_player_joining_does_not_recalculate_the_geo_already_held_in_a_shade()
        {
            var wallet = Wallet(10000);
            var shadeGeo = wallet.Apply(1, 1, WalletOperation.Death, CurrencyKind.Geo, 0, 2).Amount;
            Assert.Equal(5000, shadeGeo);
            Assert.Equal(5000, wallet.Balances[CurrencyKind.Geo]);

            wallet.Apply(1, 2, WalletOperation.Change, CurrencyKind.Geo, shadeGeo, 3);
            Assert.Equal(10000, wallet.Balances[CurrencyKind.Geo]);
        }

        [Fact]
        public void An_old_or_out_of_order_request_cannot_change_the_balance()
        {
            var wallet = Wallet();
            Assert.Equal(0u, wallet.Apply(1, 2, WalletOperation.Spend, CurrencyKind.Geo, 10, 2).Sequence);
            wallet.Apply(1, 1, WalletOperation.Spend, CurrencyKind.Geo, 10, 2);
            wallet.Apply(1, 1, WalletOperation.Spend, CurrencyKind.Geo, 10, 2);
            Assert.Equal(90, wallet.Balances[CurrencyKind.Geo]);
        }

        [Fact]
        public void Deposits_and_withdrawals_move_money_atomically()
        {
            var wallet = Wallet();
            Assert.True(wallet.Apply(1, 1, WalletOperation.Deposit, CurrencyKind.Geo, 80, 2).Accepted);
            Assert.False(wallet.Apply(2, 1, WalletOperation.Deposit, CurrencyKind.Geo, 80, 2).Accepted);
            Assert.Equal(20, wallet.Balances[CurrencyKind.Geo]);
            Assert.Equal(0, wallet.Balances[CurrencyKind.Bank]);
            wallet.Apply(1, 2, WalletOperation.CompletePayment, CurrencyKind.Geo, 0, 2);
            Assert.Equal(80, wallet.Balances[CurrencyKind.Bank]);
            Assert.True(wallet.Apply(2, 2, WalletOperation.Withdraw, CurrencyKind.Geo, 50, 2).Accepted);
            wallet.Apply(2, 3, WalletOperation.CompletePayment, CurrencyKind.Geo, 0, 2);
            Assert.False(wallet.Apply(1, 3, WalletOperation.Withdraw, CurrencyKind.Geo, 50, 2).Accepted);
            Assert.Equal(70, wallet.Balances[CurrencyKind.Geo]);
            Assert.Equal(30, wallet.Balances[CurrencyKind.Bank]);
        }

        [Fact]
        public void A_rejected_purchase_does_not_block_the_next_request()
        {
            var wallet = Wallet();
            Assert.False(wallet.Apply(1, 1, WalletOperation.Spend, CurrencyKind.Geo, 101, 1).Accepted);
            Assert.True(wallet.Apply(1, 2, WalletOperation.Spend, CurrencyKind.Geo, 100, 1).Accepted);
        }

        [Fact]
        public void Leaving_refunds_an_unfinished_payment_before_reusing_the_player_id()
        {
            var wallet = Wallet();
            wallet.Apply(1, 1, WalletOperation.Spend, CurrencyKind.Geo, 10, 1);
            wallet.CancelPayment(1);
            wallet.Forget(1);
            Assert.True(wallet.Apply(1, 1, WalletOperation.Spend, CurrencyKind.Geo, 10, 1).Accepted);
            Assert.Equal(90, wallet.Balances[CurrencyKind.Geo]);
        }

        [Fact]
        public void Overflow_and_negative_balances_are_bounded()
        {
            var wallet = new SharedWallet(SharedWallet.GeoLimit, int.MaxValue, 0, 0);
            wallet.Change(CurrencyKind.Geo, int.MaxValue);
            wallet.Change(CurrencyKind.Essence, int.MaxValue);
            wallet.Change(CurrencyKind.SpentEssence, -1);
            Assert.Equal(SharedWallet.GeoLimit, wallet[CurrencyKind.Geo]);
            Assert.Equal(int.MaxValue, wallet[CurrencyKind.Essence]);
            Assert.Equal(0, wallet[CurrencyKind.SpentEssence]);
        }

        [Fact]
        public void A_withdrawal_that_would_overflow_geo_keeps_the_bank_money()
        {
            var wallet = Wallet(SharedWallet.GeoLimit, 20);
            Assert.False(wallet.Apply(1, 1, WalletOperation.Withdraw, CurrencyKind.Geo, 20, 1).Accepted);
            Assert.Equal(20, wallet.Balances[CurrencyKind.Bank]);
        }

        [Fact]
        public void Negative_purchase_and_transfer_amounts_are_rejected()
        {
            var wallet = Wallet();
            Assert.False(wallet.Apply(1, 1, WalletOperation.Spend, CurrencyKind.Geo, -10, 1).Accepted);
            Assert.False(wallet.Apply(1, 2, WalletOperation.Deposit, CurrencyKind.Geo, -10, 1).Accepted);
            Assert.Equal(100, wallet.Balances[CurrencyKind.Geo]);
        }

        [Fact]
        public void An_interrupted_menu_returns_reserved_money_only_once()
        {
            var wallet = Wallet();
            wallet.Apply(1, 1, WalletOperation.Spend, CurrencyKind.Geo, 80, 2);
            Assert.True(wallet.Apply(1, 2, WalletOperation.CancelPayment, CurrencyKind.Geo, 0, 2).Accepted);
            wallet.Apply(1, 2, WalletOperation.CancelPayment, CurrencyKind.Geo, 0, 2);
            Assert.Equal(100, wallet.Balances[CurrencyKind.Geo]);
        }

        [Fact]
        public void A_bank_deposit_cannot_be_withdrawn_until_the_native_payment_runs()
        {
            var wallet = Wallet();
            wallet.Apply(1, 1, WalletOperation.Deposit, CurrencyKind.Geo, 80, 2);
            Assert.False(wallet.Apply(2, 1, WalletOperation.Withdraw, CurrencyKind.Geo, 80, 2).Accepted);
            wallet.CancelPayment(1);
            Assert.Equal(100, wallet.Balances[CurrencyKind.Geo]);
            Assert.Equal(0, wallet.Balances[CurrencyKind.Bank]);
        }

        [Fact]
        public void A_completed_purchase_cannot_be_refunded_by_a_late_cancel()
        {
            var wallet = Wallet();
            wallet.Apply(1, 1, WalletOperation.Spend, CurrencyKind.Geo, 80, 2);
            wallet.Apply(1, 2, WalletOperation.CompletePayment, CurrencyKind.Geo, 0, 2);
            Assert.False(wallet.Apply(1, 3, WalletOperation.CancelPayment, CurrencyKind.Geo, 0, 2).Accepted);
            Assert.Equal(20, wallet.Balances[CurrencyKind.Geo]);
        }

        [Fact]
        public void A_request_resent_after_a_drop_is_not_applied_twice()
        {
            var wallet = Wallet(10000);
            var death = wallet.Apply(7, 1, WalletOperation.Death, CurrencyKind.Geo, 0, 2);
            var resent = wallet.Apply(7, 1, WalletOperation.Death, CurrencyKind.Geo, 0, 2);
            Assert.Equal(death.Amount, resent.Amount);
            Assert.Equal(10000 - death.Amount, wallet.Balances[CurrencyKind.Geo]);
        }

        [Fact]
        public void A_client_joining_a_new_session_continues_its_numbering()
        {
            var wallet = Wallet(100);
            wallet.Adopt(7, 5);
            Assert.True(wallet.Apply(7, 6, WalletOperation.Change, CurrencyKind.Geo, 10, 1).Accepted);
            Assert.Equal(110, wallet.Balances[CurrencyKind.Geo]);
        }
    }
}
