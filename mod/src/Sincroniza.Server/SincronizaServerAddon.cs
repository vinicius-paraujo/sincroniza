using Hkmp.Api.Server;
using Sincroniza.Core.Versioning;
using Sincroniza.Protocol;
using Sincroniza.Server.Barrier;
using Sincroniza.Server.Handshake;
using Sincroniza.Server.Session;

namespace Sincroniza.Server {
    /// <summary>
    /// The server side registered with HKMP. It only composes the server features; the rules live in their own classes.
    /// </summary>
    public sealed class SincronizaServerAddon : ServerAddon {
        protected override string Name => AddonIdentity.Name;

        protected override string Version => AddonIdentity.Version;

        public override bool NeedsNetwork => true;

        public override void Initialize(IServerApi serverApi) {
            var log = ModLog.Create(Logger, "Server");
            var sender = serverApi.NetServer.GetNetworkSender<PacketId>(this);
            var receiver = serverApi.NetServer.GetNetworkReceiver<PacketId>(this, PacketFactory.Create);

            var playerCount = new PlayerCountService(sender, log);
            playerCount.Register(serverApi.ServerManager);

            new BarrierService(sender, playerCount, log).Register(receiver);

            var combat = new CombatStateService(sender);
            combat.Register(serverApi.ServerManager, receiver);

            var hello = new HelloReceiver(log);
            hello.ClientReady += playerCount.SendTo;
            hello.ClientReady += combat.SendTo;
            hello.Register(receiver);

            log.Info($"Server addon {ModVersion.Current} initialized.");
        }
    }
}
