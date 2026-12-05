using System;
using System.Linq;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Sincroniza.Core.Collection;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;

namespace Sincroniza.Server.Collection;

/// <summary>
/// Keeps the counters whose changes must count once for the whole world: mask shards and masks, vessel fragments and
/// vessels, rescued grubs and the grub father's rewards, relics held and sold, keys, eggs, pale ore and charm notches.
/// Every change is applied here, in arrival order, and the new values go to every copy and to the shared save. The
/// copies never send these values themselves.
/// </summary>
public sealed class CounterService
{
    private readonly IServerManager _manager;
    private readonly IServerAddonNetworkSender<PacketId> _sender;
    private readonly ILog _log;
    private SharedCounters _counters;

    public CounterService(IServerManager manager, IServerAddonNetworkSender<PacketId> sender, ILog log)
    {
        _manager = manager; _sender = sender; _log = log;
    }

    public void Register(IServerAddonNetworkReceiver<PacketId> receiver)
    {
        receiver.RegisterPacketHandler<CounterRequestPacket>(PacketId.CounterRequest, Request);
        // The server outlives each hosted session, and the next one brings its own save.
        _manager.PlayerDisconnectEvent += left =>
        {
            if (_manager.Players.All(player => player.Id == left.Id)) _counters = null;
        };
    }

    /// <summary>Applies the gain an item source brings. Returns null for an unknown gain.</summary>
    public CounterResult Apply(string operationId, byte operation) =>
        operation > (byte)CounterOperation.GrubReward ? null : Apply(operationId, new CounterChange((CounterOperation)operation));

    /// <summary>Applies a change on behalf of a player and tells every copy.</summary>
    public CounterResult Apply(string operationId, CounterChange change)
    {
        SharedCounters counters = Counters();
        uint previous = counters.Version;
        CounterResult result = counters.Apply(operationId, change);
        if (counters.Version != previous) Changed(counters, operationId, change);
        else if (!result.Accepted) _log.Info($"Counter change {change} ({operationId}) refused: {Describe(counters.Current)}.");
        return result;
    }

    private void Request(ushort player, CounterRequestPacket packet)
    {
        IServerPlayer current = _manager.GetPlayer(player);
        if (current == null || string.IsNullOrEmpty(current.AuthKey) || string.IsNullOrEmpty(packet.Id)) return;
        CounterChange change = Change(packet);
        if (change == null) return;
        // A player's own identifier is prefixed with the player, so two players never collide on it; a change of the
        // world, such as opening a door, is meant to collide, so it is applied once.
        string id = packet.WorldWide ? "world/" + packet.Id : current.AuthKey + "/" + packet.Id;
        CounterResult result;
        try { result = Apply(id, change); }
        catch (ArgumentException error)
        {
            _log.Warn($"Counter change {change} from {current.Username} rejected: {error.Message}");
            return;
        }
        _sender.SendEvent(PacketId.CounterReply, new CounterReplyPacket
        {
            Id = packet.Id,
            Accepted = result.Accepted,
            Before = result.Before,
            Version = result.Version,
        }, player);
    }

    private static CounterChange Change(CounterRequestPacket packet)
    {
        if (packet.Operation > (byte)CounterOperation.RelicSale || packet.Field >= CounterValues.Fields.Length) return null;
        return new CounterChange((CounterOperation)packet.Operation, (CounterField)packet.Field, packet.Amount);
    }

    private SharedCounters Counters()
    {
        if (_counters != null) return _counters;
        var initial = new CounterValues();
        foreach (CounterField field in CounterValues.Fields) initial[field] = Stored(field);
        _counters = new SharedCounters(initial);
        CounterValues start = _counters.Current;
        _log.Info($"Shared counters loaded: {Describe(start)}.");
        return _counters;
    }

    // A new game has no stored value yet; the game's own starting value applies.
    private int Stored(CounterField field)
    {
        string name = CounterValues.SaveName(field);
        if (_manager.TryGetSharedInt(name, out int value)) return value;
        int fallback = field switch
        {
            CounterField.MaxHealthBase => 5,
            CounterField.CharmSlots => 3,
            _ => 0,
        };
        _log.Info($"Shared counter {name} not in the save yet; starting at {fallback}.");
        return fallback;
    }

    private void Changed(SharedCounters counters, string operationId, CounterChange change)
    {
        CounterValues values = counters.Current;
        foreach (CounterField field in CounterValues.Fields) _manager.SetSharedInt(CounterValues.SaveName(field), values[field]);
        _log.Info($"Counter change {change} ({operationId}) applied, version {counters.Version}: {Describe(values)}.");
        var packet = new CountersPacket { Values = values, Version = counters.Version };
        foreach (IServerPlayer player in _manager.Players) _sender.SendEvent(PacketId.Counters, packet, player.Id);
    }

    private static string Describe(CounterValues values) =>
        string.Join(", ", CounterValues.Fields.Select(field => $"{CounterValues.SaveName(field)} {values[field]}"));
}
