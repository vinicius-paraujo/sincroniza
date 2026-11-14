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
            Diagnostics.LogContext.Attach(clientApi.ClientManager, clientApi.NetClient, ModLog.Session);
            Texts = new Localizer(EmbeddedTextLoader.Load(), GameLanguage.Current);
            Bosses = EmbeddedBossLoader.Load(log);

            var sender = clientApi.NetClient.GetNetworkSender<PacketId>(this);
            var receiver = clientApi.NetClient.GetNetworkReceiver<PacketId>(this, PacketFactory.Create);

            Diagnostics.FlightRecorder.Attach(clientApi, sender, receiver, log);
            new HelloSender(sender, log).Register(clientApi.ClientManager);
            var visuals = VisualClient.Attach(clientApi, sender, receiver, SincronizaMod.Visuals, Texts, log);

            PlayerCount = new PlayerCountReceiver(log);
            PlayerCount.Register(receiver, clientApi.ClientManager);

            CombatPlayers = CombatPlayers.Attach(clientApi, sender, receiver);

            new SaveBackupService(log).Register();
            SharedInventoryRefresh.Attach(log);
            new BenchRestSync(sender, clientApi.NetClient, log).Register(receiver);
            Helper.HelperDirector.Attach(clientApi.NetClient, sender, receiver, log);
            var seats = new SeatRequester(sender, clientApi.NetClient);
            seats.Register(receiver);
            BenchSeating.Attach(seats, log);
            var wallet = new WalletClient(sender, clientApi.NetClient, log);
            wallet.Register(clientApi.ClientManager, receiver);
            new WalletPayments(wallet, log).Register();
            EnemyCoinClient.Attach(clientApi.ClientManager, clientApi.NetClient, sender, receiver, wallet, log);

            var fight = new FightClient(Bosses, sender);
            fight.Register(clientApi.ClientManager, receiver);
            CombatPlayers.Fight = fight.Roster;
            new DifficultyScaler(Bosses, scene => fight.Roster.InScene(scene) ? fight.Roster.InitialCount : PlayerCount.Count, log).Register();
            new TraitorLordLanding(log).Register();
            new SoulMasterDescent(sender, receiver, clientApi.ClientManager, CombatPlayers, log).Register();
            LateMachines.Attach(Bosses, log);
            new MimicDisguise(Bosses, sender, receiver, clientApi.NetClient, visuals?.Sheets, log).Register();
            var targeting = new BossTargeting(Bosses, new TargetPlayers(clientApi.ClientManager, CombatPlayers), clientApi.NetClient, log);
            targeting.Register();
            fight.RosterChanged += targeting.Refresh;
            CombatPlayers.Changed += targeting.Refresh;
            clientApi.ClientManager.PlayerLeaveSceneEvent += _ => targeting.Refresh();
            clientApi.ClientManager.PlayerDisconnectEvent += _ => targeting.Refresh();

            var barrier = new BarrierClient(new FightStarts(Bosses, log), WaitingIndicator.Create(Texts), sender,
                clientApi.ClientManager, clientApi.NetClient, () => PlayerCount.Count, log,
                () => CombatPlayers.LocalStatus == Sincroniza.Core.Session.CombatStatus.Spectating,
                id => fight.State?.FightId == id && fight.ActiveIn(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name));
            barrier.Register(receiver);
            CorridorHolds.Attach(Bosses, barrier, sender, receiver, clientApi.NetClient, log);
            new FightEndObserver(fight, () => clientApi.ClientManager.IsSceneHost, log).Register();
            SpectatorClient.Attach(clientApi.ClientManager, CombatPlayers, fight, Texts, log);
            ReconnectionClient.Attach(clientApi.ClientManager, Texts, log);

            log.Info($"Client addon {ModVersion.Current} initialized.");
        }
    }
}
