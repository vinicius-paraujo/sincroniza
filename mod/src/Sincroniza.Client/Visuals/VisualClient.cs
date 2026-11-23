using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Localization;
using Sincroniza.Core.Logging;
using Sincroniza.Core.Visuals;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Client.Visuals;

public sealed class VisualClient : MonoBehaviour
{
    private readonly VisualRoster _remote = new VisualRoster();
    private IClientManager _manager;
    private INetClient _network;
    private IClientAddonNetworkSender<PacketId> _sender;
    private VisualSettings _settings;
    private uint _sequence;
    private readonly MissingSkinNotice _missing = new MissingSkinNotice();
    private Localizer _texts;
    private VisualToast _toast;
    public VisualSheets Sheets { get; private set; }
    public VisualSettings Settings => _settings;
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
        VisualClient client = host.AddComponent<VisualClient>();
        client._manager = api.ClientManager;
        client._network = api.NetClient;
        client._sender = sender;
        client._settings = settings;
        client._texts = texts;
        client.Sheets = new VisualSheets(log);
        client.Sheets.Worn = client.Worn;
        VisualBody.Register();
        receiver.RegisterPacketHandler<VisualStatePacket>(PacketId.VisualState, client.Receive);
        api.ClientManager.ConnectEvent += () => { client._remote.Clear(); client._missing.Reset(); client.Send(); };
        api.ClientManager.DisconnectEvent += client._remote.Clear;
        api.ClientManager.PlayerDisconnectEvent += player => { if (player != null) client._remote.Remove(player.Id); };
        // HKMP publishes this event after assigning the pooled body and its animation library.
        api.ClientManager.PlayerEnterSceneEvent += client.Bind;
        VisualMenu.Attach(client, texts, log);
        return client;
    }

    public void Choose(byte visual)
    {
        if (Sheets.Resolve(visual) != visual) return;
        _settings.Selected = visual;
        ApplyLocal();
        Send();
    }

    private ICollection<byte> Worn()
    {
        var worn = new HashSet<byte>(_remote.Players.Values.Select(state => state.Visual)) { Selected };
        return worn;
    }

    private void Receive(VisualStatePacket packet)
    {
        if (!_remote.Set(packet.Player, packet.Visual, packet.Sequence) || !_manager.TryGetPlayer(packet.Player, out IClientPlayer player)) return;
        Bind(player);
        // This game draws that player as the default knight; say why once, instead of leaving it unexplained.
        if (_missing.ShouldShow(packet.Visual, Sheets.Has(packet.Visual)))
        {
            if (_toast == null) _toast = VisualToast.Create();
            _toast.Show(_texts.Get("visuals.missing.title"), _texts.Get("visuals.missing.body", player.Username));
        }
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
        foreach (IClientPlayer player in _manager.Players) Bind(player);
    }
}
