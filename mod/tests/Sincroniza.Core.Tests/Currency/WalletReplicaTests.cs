using Sincroniza.Core.Currency;
using Xunit;

namespace Sincroniza.Core.Tests.Currency
{
    public class WalletReplicaTests
    {
        private static SharedWallet Balances(int geo) => new SharedWallet(geo, 0, 0, 0);

        [Fact]
        public void A_remote_snapshot_keeps_local_pickups_that_have_not_been_acknowledged()
        {
            var client = new WalletReplica();
            client.Receive(1, 0, Balances(100));
            client.Enqueue(WalletOperation.Change, CurrencyKind.Geo, 5);
            client.Enqueue(WalletOperation.Change, CurrencyKind.Geo, 7);
            client.Receive(2, 0, Balances(110));
            Assert.Equal(122, client.Balance(CurrencyKind.Geo));
            Assert.Equal(1u, client.First.Sequence);
        }

        [Fact]
        public void Acknowledgement_does_not_add_a_pickup_twice()
        {
            var client = new WalletReplica();
            client.Receive(1, 0, Balances(100));
            client.Enqueue(WalletOperation.Change, CurrencyKind.Geo, 5);
            client.Enqueue(WalletOperation.Change, CurrencyKind.Geo, 7);
            Assert.Equal(1u, client.Receive(2, 1, Balances(105)));
            Assert.Equal(112, client.Balance(CurrencyKind.Geo));
            Assert.Equal(2u, client.First.Sequence);
            client.Receive(3, 2, Balances(112));
            Assert.Equal(112, client.Balance(CurrencyKind.Geo));
            Assert.Null(client.First);
        }

        [Fact]
        public void A_newer_balance_can_acknowledge_a_request_before_its_original_reply()
        {
            var client = new WalletReplica();
            client.Receive(1, 0, Balances(100));
            client.Enqueue(WalletOperation.Spend, CurrencyKind.Geo, 80);
            Assert.Equal(1u, client.Receive(3, 1, Balances(25)));
            Assert.Equal(0u, client.Receive(2, 1, Balances(20)));
            Assert.Equal(25, client.Balance(CurrencyKind.Geo));
        }

        [Fact]
        public void A_stale_snapshot_can_confirm_a_request_without_replacing_the_newer_balance()
        {
            var client = new WalletReplica();
            client.Receive(1, 0, Balances(100));
            client.Enqueue(WalletOperation.Change, CurrencyKind.Geo, 5);
            client.Receive(4, 0, Balances(120));
            Assert.Equal(1u, client.Receive(3, 1, Balances(105)));
            Assert.Equal(120, client.Balance(CurrencyKind.Geo));
        }

        [Fact]
        public void A_purchase_waits_for_the_server_before_changing_the_visible_balance()
        {
            var client = new WalletReplica();
            client.Receive(1, 0, Balances(100));
            client.Enqueue(WalletOperation.Spend, CurrencyKind.Geo, 80);
            Assert.Equal(100, client.Balance(CurrencyKind.Geo));
        }

        [Fact]
        public void Reconnection_discards_the_previous_sessions_requests_and_balance()
        {
            var client = new WalletReplica();
            client.Receive(12, 0, Balances(100));
            client.Enqueue(WalletOperation.Change, CurrencyKind.Geo, 5);
            client.Reset();
            Assert.False(client.Ready);
            Assert.Null(client.First);
            client.Receive(1, 0, Balances(20));
            Assert.Equal(20, client.Balance(CurrencyKind.Geo));
            Assert.Equal(1u, client.Enqueue(WalletOperation.Spend, CurrencyKind.Geo, 10).Sequence);
        }

        [Fact]
        public void A_suspended_replica_keeps_its_queue_for_the_reconnection()
        {
            var client = new WalletReplica();
            client.Receive(1, 0, Balances(100));
            client.Enqueue(WalletOperation.Change, CurrencyKind.Geo, 5);
            client.Enqueue(WalletOperation.Change, CurrencyKind.Geo, 7);
            client.Suspend();
            Assert.False(client.Ready);
            Assert.Equal(12, client.Pending(CurrencyKind.Geo));
            Assert.Equal(1u, client.Receive(1, 1, Balances(105)));
            Assert.Equal(112, client.Balance(CurrencyKind.Geo));
            Assert.Equal(2u, client.First.Sequence);
        }
    }
}
