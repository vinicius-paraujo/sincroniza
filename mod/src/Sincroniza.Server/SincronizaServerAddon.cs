using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Session;
using Sincroniza.Core.Versioning;
using Sincroniza.Protocol;
using Sincroniza.Server.Barrier;
using Sincroniza.Server.Benches;
using Sincroniza.Server.Bosses;
using Sincroniza.Server.Bosses.Fights;
using Sincroniza.Server.Collection;
using Sincroniza.Server.Currency;
using Sincroniza.Server.Handshake;
using Sincroniza.Server.Helper;
using Sincroniza.Server.Saves;
using Sincroniza.Server.Session;
using Sincroniza.Server.Visuals;

namespace Sincroniza.Server;

/// <summary>
/// The server side registered with HKMP. It only composes the server features; the rules live in their own classes.
/// </summary>
public sealed class SincronizaServerAddon : ServerAddon
{
    protected override string Name => AddonIdentity.Name;

    protected override string Version => AddonIdentity.Version;

    public override bool NeedsNetwork => true;

    public override void Initialize(IServerApi serverApi)
    {
        ILog log = ModLog.Create(Logger, "Server");
        IServerAddonNetworkSender<PacketId> sender = serverApi.NetServer.GetNetworkSender<PacketId>(this);
        IServerAddonNetworkReceiver<PacketId> receiver = serverApi.NetServer.GetNetworkReceiver<PacketId>(this, PacketFactory.Create);

        new Diagnostics.FlightService(serverApi.ServerManager, sender).Register(receiver);

        var playerCount = new PlayerCountService(sender, log);
        playerCount.Register(serverApi.ServerManager);

        // Every handler and event of the server runs on its thread, so the countdown is scheduled there too.
        var barrier = new BarrierService(sender, playerCount, log, serverApi.ServerManager,
            (seconds, action) => serverApi.Schedule(System.TimeSpan.FromSeconds(seconds), action));
        barrier.Register(receiver);

        var combat = new CombatStateService(sender);
        combat.Register(serverApi.ServerManager, receiver, playerCount);

        var fights = new FightService(serverApi.ServerManager, sender, log);
        fights.Register(receiver, playerCount);
        barrier.FightStarted += fights.Start;
        combat.StateChanged += fights.Report;
        combat.StateChanged += (id, status) => serverApi.ServerManager.SetMayHostScenes(id, RoomHosting.MayHost(status));

        new BenchRestService(serverApi.ServerManager, sender, log).Register(receiver);
        new HelperService(serverApi.ServerManager, sender).Register(receiver);
        new FalseSpellService(serverApi.ServerManager, sender).Register(receiver);
        new SeatService(sender).Register(serverApi.ServerManager, receiver);
        var visuals = new VisualService(sender);
        visuals.Register(serverApi.ServerManager, receiver);
        var wallet = new WalletService(serverApi.ServerManager, sender, log);
        wallet.Register(receiver);
        new EnemyCoinService(serverApi.ServerManager, sender, wallet, log).Register(receiver);
        var counters = new CounterService(serverApi.ServerManager, sender, log);
        counters.Register(receiver);
        new SourceGrantService(serverApi.ServerManager, sender, log, counters).Register(receiver);
        new PurchaseService(serverApi.ServerManager, sender, log).Register(receiver);

        var hello = new HelloReceiver(log);
        hello.ClientReady += playerCount.SendTo;
        hello.ClientReady += combat.SendTo;
        hello.ClientReady += fights.SendTo;
        hello.ClientReady += visuals.SendTo;
        hello.Register(receiver);

        log.Info($"Server addon {ModVersion.Current} initialized.");
    }
}
