using System.Collections.Generic;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Visuals;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Visuals;

/// <summary>
/// Keeps the last skin choice of every connected player and passes it on. The server accepts any skin number; each
/// copy decides whether it can draw it.
/// </summary>
public sealed class VisualService
{
    private readonly VisualRoster _roster = new VisualRoster();
    private readonly IServerAddonNetworkSender<PacketId> _sender;
    private IServerManager _manager;

    public VisualService(IServerAddonNetworkSender<PacketId> sender) => _sender = sender;

    public void Register(IServerManager manager, IServerAddonNetworkReceiver<PacketId> receiver)
    {
        _manager = manager;
        receiver.RegisterPacketHandler<VisualChoicePacket>(PacketId.VisualChoice, OnChoice);
        // HKMP hands each instance of a collection to the handler on its own.
        receiver.RegisterPacketHandler<VisualStateRequestPacket>(PacketId.VisualStateRequest, OnRequest);
        manager.PlayerDisconnectEvent += player => OnPlayerLeft(player.Id);
    }

    /// <summary>The look a player chose, or the game's own knight when none was announced.</summary>
    public SkinChoice VisualOf(ushort player) => _roster.Get(player);

    /// <summary>
    /// Records a player's own choice and sends it to everyone. The request carries no player ID, so a connection can
    /// only change its own appearance; the client's sequence drops a choice older than the one recorded.
    /// </summary>
    public void OnChoice(ushort player, VisualChoicePacket choice)
    {
        if (!_manager.TryGetPlayer(player, out _) || !_roster.Set(player, choice.Visual, choice.Hud, choice.Sequence)) return;
        _sender.BroadcastEvent(PacketId.VisualState, Packet(player, _roster.Players[player]));
    }

    /// <summary>
    /// Answers a copy that does not know a connected player's choice. A player with nothing recorded is answered with
    /// the game's knight at sequence zero, which any real choice later replaces.
    /// </summary>
    public void OnRequest(ushort asker, VisualStateRequestPacket request)
    {
        if (!_manager.TryGetPlayer(request.Player, out _)) return;
        VisualState state = _roster.Players.TryGetValue(request.Player, out VisualState known) ? known : new VisualState(SkinChoice.Default, SkinChoice.Default, 0);
        _sender.SendEvent(PacketId.VisualState, Packet(request.Player, state), asker);
    }

    /// <summary>Sends every recorded choice to a player who just joined.</summary>
    public void SendTo(ushort player)
    {
        foreach (KeyValuePair<ushort, VisualState> choice in _roster.Players)
        {
            // Several players share this packet ID in one tick; single-data sends overwrite each other.
            _sender.SendEvent(PacketId.VisualState, Packet(choice.Key, choice.Value), player);
        }
    }

    public void OnPlayerLeft(ushort player) => _roster.Remove(player);

    private static VisualStatePacket Packet(ushort player, VisualState state) => new VisualStatePacket
    {
        Player = player,
        Visual = state.Visual,
        Hud = state.Hud,
        Sequence = state.Sequence,
    };
}
