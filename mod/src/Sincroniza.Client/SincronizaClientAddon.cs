using Hkmp.Api.Client;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Benches;
using Sincroniza.Client.Bosses;
using Sincroniza.Client.Connection;
using Sincroniza.Client.Currency;
using Sincroniza.Client.Difficulty;
using Sincroniza.Client.Handshake;
using Sincroniza.Client.Localization;
using Sincroniza.Client.Saves;
using Sincroniza.Client.Session;
using Sincroniza.Client.Spectating;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Versioning;
using Sincroniza.Protocol;

namespace Sincroniza.Client {
    /// <summary>
    /// The client side registered with HKMP. It only composes the client features; the rules live in their own classes.
    /// </summary>
    public sealed class SincronizaClientAddon : ClientAddon {
        protected override string Name => AddonIdentity.Name;

        protected override string Version => AddonIdentity.Version;

        public override bool NeedsNetwork => true;

        /// <summary>Available to the client features composed below once they need user-facing texts.</summary>
        internal Localizer Texts { get; private set; }

        /// <summary>The boss fights the mod knows, for the barrier, the damage rule and the spectator.</summary>
        internal Sincroniza.Core.Bosses.BossCatalog Bosses { get; private set; }

        /// <summary>The N announced by the server, for the features that balance by player count.</summary>
        internal PlayerCountReceiver PlayerCount { get; private set; }

        internal CombatPlayers CombatPlayers { get; private set; }

        public override void Initialize(IClientApi clientApi) {
            var log = ModLog.Create(Logger, "Client");
            Texts = new Localizer(EmbeddedTextLoader.Load(), GameLanguage.Current);
            Bosses = EmbeddedBossLoader.Load(log);

            var sender = clientApi.NetClient.GetNetworkSender<PacketId>(this);
            var receiver = clientApi.NetClient.GetNetworkReceiver<PacketId>(this, PacketFactory.Create);

            new HelloSender(sender, log).Register(clientApi.ClientManager);
            VisualClient.Attach(clientApi, sender, receiver, SincronizaMod.Visuals, Texts, log);

            PlayerCount = new PlayerCountReceiver(log);
            PlayerCount.Register(receiver, clientApi.ClientManager);

            CombatPlayers = CombatPlayers.Attach(clientApi, sender, receiver);

            new SaveBackupService(log).Register();
            SharedInventoryRefresh.Attach(log);
            new BenchRestSync(sender, clientApi.NetClient, log).Register(receiver);
            var seats = new SeatRequester(sender, clientApi.NetClient);
            seats.Register(receiver);
            BenchSeating.Attach(seats, log);
            var wallet = new WalletClient(sender, clientApi.NetClient, log);
            wallet.Register(clientApi.ClientManager, receiver);
            new WalletPayments(wallet, log).Register();
            EnemyCoinClient.Attach(clientApi.ClientManager, clientApi.NetClient, sender, receiver, wallet, log);

            new DifficultyScaler(Bosses, () => PlayerCount.Count, log).Register();
            new BossTargeting(Bosses, new TargetPlayers(clientApi.ClientManager, CombatPlayers), clientApi.NetClient, log).Register();

            new BarrierClient(new FightStarts(Bosses, log), WaitingIndicator.Create(Texts), sender,
                clientApi.ClientManager, clientApi.NetClient, () => PlayerCount.Count, log,
                () => CombatPlayers.Spectating).Register(receiver);

            var fight = new FightClient(Bosses, sender);
            fight.Register(clientApi.ClientManager, receiver);
            new FightEndObserver(fight, log).Register();
            SpectatorClient.Attach(clientApi.ClientManager, CombatPlayers, fight, Texts, log);
            ReconnectionClient.Attach(clientApi.ClientManager, Texts, log);

            log.Info($"Client addon {ModVersion.Current} initialized.");
        }
    }
}
