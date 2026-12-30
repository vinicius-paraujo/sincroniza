using System;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Benches;
using Sincroniza.Client.Bosses;
using Sincroniza.Client.Bosses.Fights;
using Sincroniza.Client.Bosses.Targeting;
using Sincroniza.Client.Collection;
using Sincroniza.Client.Connection;
using Sincroniza.Client.Currency;
using Sincroniza.Client.Difficulty;
using Sincroniza.Client.Handshake;
using Sincroniza.Client.Localization;
using Sincroniza.Client.Saves;
using Sincroniza.Client.Session;
using Sincroniza.Client.Spectating;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Barrier;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Versioning;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Client;

/// <summary>
/// The client side registered with HKMP. It only composes the client features; the rules live in their own classes.
/// </summary>
public sealed class SincronizaClientAddon : ClientAddon
{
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

    public override void Initialize(IClientApi clientApi)
    {
        ILog log = ModLog.Create(Logger, "Client");
        Diagnostics.LogContext.Attach(clientApi.ClientManager, clientApi.NetClient, ModLog.Session);
        Texts = new Localizer(EmbeddedTextLoader.Load(), GameLanguage.Current);
        Bosses = EmbeddedBossLoader.Load(log);

        IClientAddonNetworkSender<PacketId> sender = clientApi.NetClient.GetNetworkSender<PacketId>(this);
        IClientAddonNetworkReceiver<PacketId> receiver = clientApi.NetClient.GetNetworkReceiver<PacketId>(this, PacketFactory.Create);

        Diagnostics.FlightRecorder.Attach(clientApi, sender, receiver, log);
        new HelloSender(sender, log).Register(clientApi.ClientManager);
        Feedback.FeedbackOverlay.Attach(Texts, SincronizaMod.Settings);
        // The fight client is built further down; the menu only asks once the player confirms a skin.
        FightClient fight = null;
        VisualDriver visuals = VisualComposition.Attach(clientApi, sender, receiver, SincronizaMod.Settings, Texts,
            () => fight != null && GameManager.instance != null && fight.ActiveIn(GameManager.instance.sceneName), log);

        PlayerCount = new PlayerCountReceiver(log);
        PlayerCount.Register(receiver, clientApi.ClientManager);

        CombatPlayers = CombatPlayers.Attach(clientApi, sender, receiver);

        new SaveBackupService(log).Register();
        SharedInventoryRefresh.Attach(log);
        Helper.HelperDirector.Attach(clientApi.NetClient, sender, receiver, log);
        var seats = new SeatRequester(sender, clientApi.NetClient);
        seats.Register(receiver);
        var seating = BenchSeating.Attach(seats, log);
        new BenchRestSync(sender, clientApi.NetClient, log, () => seating.SatDown).Register(receiver);
        var wallet = new WalletClient(sender, clientApi.NetClient, log);
        wallet.Register(clientApi.ClientManager, receiver);
        new WalletPayments(wallet, log).Register();
        EnemyCoinClient.Attach(clientApi.ClientManager, clientApi.NetClient, sender, receiver, wallet, log);
        var counters = CounterClient.Attach(clientApi.NetClient, sender, receiver, log);
        SourceGrantClient.Attach(clientApi.ClientManager, clientApi.NetClient, sender, receiver, log, counters);
        PurchaseClient.Attach(clientApi.ClientManager, clientApi.NetClient, sender, receiver, log);

        fight = new FightClient(Bosses, sender);
        fight.Register(clientApi.ClientManager, receiver);
        CombatPlayers.Fights = fight.Rosters;
        var counted = new CountedPlayers(clientApi.ClientManager, PlayerCount);
        new DifficultyScaler(Bosses, () => fight.BalancedPlayers(counted.Count), log).Register();
        new TraitorLordLanding(log).Register();
        new SoulMasterDescent(sender, receiver, clientApi.ClientManager, CombatPlayers, log).Register();
        var targeting = new BossTargeting(Bosses, new TargetPlayers(clientApi.ClientManager, CombatPlayers), clientApi.NetClient,
            () => clientApi.ClientManager.IsSceneHost, log);
        targeting.Register();
        var targetPlayers = new TargetPlayers(clientApi.ClientManager, CombatPlayers);
        new WalkerReach(targetPlayers, log).Register();
        new CameraReach(targetPlayers, log).Register();
        new ActiveRegionReach(targetPlayers, log).Register();
        fight.RosterChanged += targeting.Refresh;
        CombatPlayers.Changed += targeting.Refresh;
        clientApi.ClientManager.PlayerLeaveSceneEvent += _ => targeting.Refresh();
        clientApi.ClientManager.PlayerDisconnectEvent += _ => targeting.Refresh();

        var indicator = WaitingIndicator.Create(Texts);
        Func<MaskOwner, Texture> maskAtlas = null;
        if (visuals != null) maskAtlas = visuals.MaskAtlas;
        indicator.AtlasOf = maskAtlas;
        var barrier = new BarrierClient(new FightStarts(Bosses, log), indicator, sender,
            clientApi.ClientManager, clientApi.NetClient, () => counted.Count, log,
            () => CombatPlayers.LocalSpectates, fight.ActiveHere, counted.Includes);
        barrier.Register(receiver);
        new FightEndObserver(fight, () => clientApi.ClientManager.IsSceneHost, log).Register();
        SpectatorClient.Attach(clientApi.ClientManager, CombatPlayers, fight, Texts, maskAtlas, log);
        ReconnectionClient.Attach(clientApi.ClientManager, Texts, log);

        log.Info($"Client addon {ModVersion.Current} initialized.");
    }
}
