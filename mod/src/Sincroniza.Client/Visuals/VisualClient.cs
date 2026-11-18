using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Visuals;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Client.Visuals
{
    public sealed class VisualClient : MonoBehaviour
    {
        private readonly VisualRoster _remote = new VisualRoster();
        private IClientManager _manager;
        private INetClient _network;
        private IClientAddonNetworkSender<PacketId> _sender;
        private VisualSettings _settings;
        private uint _sequence;
        public VisualSheets Sheets { get; private set; }
        public byte Selected => Sheets.Resolve(_settings.Selected);

        /// <returns>The client, or null when another skin mod owns the knight's look.</returns>
        public static VisualClient Attach(IClientApi api, IClientAddonNetworkSender<PacketId> sender,
            IClientAddonNetworkReceiver<PacketId> receiver, VisualSettings settings, Localizer texts, ILog log)
        {
            // Another skin mod owns the knight's texture here, so nothing of this system may touch it. The server
            // still broadcasts other players' choices, which this client ignores.
            if (!settings.SkinsEnabled)
            {
                receiver.RegisterPacketHandler<VisualStatePacket>(PacketId.VisualState, _ => { });
                return null;
            }

            var host = new GameObject("Sincroniza Visuals");
            DontDestroyOnLoad(host);
            var client = host.AddComponent<VisualClient>();
            client._manager = api.ClientManager;
            client._network = api.NetClient;
            client._sender = sender;
            client._settings = settings;
            client.Sheets = new VisualSheets(log);
            VisualBody.Register();
            receiver.RegisterPacketHandler<VisualStatePacket>(PacketId.VisualState, client.Receive);
            api.ClientManager.ConnectEvent += () => { client._remote.Clear(); client.Send(); };
            api.ClientManager.DisconnectEvent += client._remote.Clear;
            api.ClientManager.PlayerDisconnectEvent += player => { if (player != null) client._remote.Remove(player.Id); };
            // HKMP publishes this event after assigning the pooled body and its animation library.
            api.ClientManager.PlayerEnterSceneEvent += client.Bind;
            VisualMenu.Attach(client, texts, log);
            return client;
        }

        public void Choose(byte visual)
        {
            if (!VisualCatalog.Contains(visual) || Sheets.Resolve(visual) != visual) return;
            _settings.Selected = visual;
            ApplyLocal();
            Send();
        }

        private void Receive(VisualStatePacket packet)
        {
            if (_remote.Set(packet.Player, packet.Visual, packet.Sequence)
                && _manager.TryGetPlayer(packet.Player, out var player)) Bind(player);
        }

        private void Bind(IClientPlayer player)
        {
            if (player.IsInLocalScene && player.PlayerObject != null)
                VisualBody.Apply(player.PlayerObject, Sheets, _remote.Get(player.Id));
        }

        private void ApplyLocal()
        {
            if (HeroController.instance != null) VisualBody.Apply(HeroController.instance.gameObject, Sheets, Selected);
        }

        private void Send()
        {
            if (_network.IsConnected) _sender.SendSingleData(PacketId.VisualChoice,
                new VisualChoicePacket { Visual = Selected, Sequence = ++_sequence });
        }

        private void Update()
        {
            ApplyLocal();
            // Also discover bodies when the client starts after HKMP has already raised its scene events.
            foreach (var player in _manager.Players) Bind(player);
        }
    }
}
