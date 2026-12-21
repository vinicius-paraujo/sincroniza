using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Client.Networking;
using Sincroniza.Core.Visuals;
using Sincroniza.Protocol;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// Owns the skin choices of the other players. The server is their source: a connected player whose choice this copy
/// does not know is asked for, and asked again until the answer arrives.
/// </summary>
internal sealed class ChoiceOwner : IVisualOwner
{
    private readonly Dictionary<ushort, RemoteChoice> _choices = new Dictionary<ushort, RemoteChoice>();
    private readonly IClientAddonNetworkSender<PacketId> _sender;
    private readonly VisualTrace _trace;

    public ChoiceOwner(IClientAddonNetworkSender<PacketId> sender, VisualTrace trace)
    {
        _sender = sender;
        _trace = trace;
    }

    public string Name => "choices";

    public string StateName => string.Join(", ", _choices.Select(pair => $"{pair.Key}:{pair.Value.State}"));

    /// <summary>The skins someone in the session wears; their sheets are never unloaded.</summary>
    public IEnumerable<SkinChoice> Worn => _choices.Values.Where(choice => choice.State == ChoiceState.Known).Select(choice => choice.Visual);

    /// <summary>Each remote player whose choice is known, with that choice.</summary>
    public IEnumerable<KeyValuePair<ushort, SkinChoice>> Known =>
        _choices.Where(pair => pair.Value.State == ChoiceState.Known).Select(pair => new KeyValuePair<ushort, SkinChoice>(pair.Key, pair.Value.Visual));

    /// <summary>The HUDs the connected players chose, for the masks of the waiting band.</summary>
    public IEnumerable<SkinChoice> Huds => _choices.Values.Where(choice => choice.State == ChoiceState.Known).Select(choice => choice.Hud);

    /// <summary>A remote player's HUD, or the game's own while it is not known.</summary>
    public SkinChoice HudOf(ushort player) =>
        _choices.TryGetValue(player, out RemoteChoice choice) && choice.State == ChoiceState.Known ? choice.Hud : SkinChoice.Default;

    public bool TryGetVisual(ushort player, out SkinChoice visual)
    {
        bool known = _choices.TryGetValue(player, out RemoteChoice choice) && choice.State == ChoiceState.Known;
        visual = known ? choice.Visual : SkinChoice.Default;
        return known;
    }

    /// <summary>Requests the unknown choices of the connected players and forgets the players who left.</summary>
    public void Tick(ICollection<ushort> connected, float seconds)
    {
        var requests = new List<ushort>();
        foreach (ushort player in connected)
        {
            RemoteChoice choice = Choice(player);
            if (choice.Connected() == ChoiceAction.Request || choice.Elapse(seconds) == ChoiceAction.RequestAgain) requests.Add(player);
        }
        foreach (ushort gone in _choices.Keys.Where(player => !connected.Contains(player)).ToList())
        {
            _choices[gone].Left();
            _choices.Remove(gone);
        }
        if (requests.Count > 0) Request(requests);
    }

    public void Received(VisualStatePacket state)
    {
        if (Choice(state.Player).Received(state.Visual, state.Hud, state.Sequence) == ChoiceAction.Store)
            _trace.ChoiceStored(state.Player, state.Visual.ToString(), state.Sequence);
    }

    /// <summary>This copy left the server; every choice it knew ends.</summary>
    public void Disconnected()
    {
        foreach (RemoteChoice choice in _choices.Values) choice.Left();
        _choices.Clear();
    }

    public void Reset()
    {
        foreach (RemoteChoice choice in _choices.Values) choice.Failure();
    }

    private RemoteChoice Choice(ushort player)
    {
        if (!_choices.TryGetValue(player, out RemoteChoice choice)) _choices[player] = choice = new RemoteChoice();
        return choice;
    }

    private void Request(IEnumerable<ushort> players)
    {
        foreach (ushort player in players)
        {
            _trace.ChoiceRequested(player);
            // Several requests share this packet ID in one tick; single-data sends would overwrite each other.
            _sender.SendEvent(PacketId.VisualStateRequest, new VisualStateRequestPacket { Player = player });
        }
    }
}
