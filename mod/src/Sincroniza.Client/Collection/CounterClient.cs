using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using HutongGames.PlayMaker;
using MonoMod.RuntimeDetour;
using Sincroniza.Client.StateMachines;
using Sincroniza.Core.Collection;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Client.Collection;

/// <summary>
/// Keeps this copy's shared counters (masks, vessels, grubs, relics, keys, eggs, ore, notches) equal to the server's.
/// The game changes a counter by reading the local value, adding and writing; two copies doing that at once lose a
/// change, complete the same mask twice or spend the same key twice. So before the game changes a counter here, the
/// server applies the change and answers with the counters just before it. They are written back, and the game's own
/// state then reaches exactly the server's result, with its own panels and effects. A spend the server refuses takes
/// the game's own path for a player without the item. Updates from the server wait while such a change runs, so they
/// never land between the write and the game's own change.
/// </summary>
public sealed class CounterClient : MonoBehaviour
{
    private static readonly TimeSpan Resend = TimeSpan.FromSeconds(5);
    // A pickup whose end is never seen still lets updates through after this long.
    private const float LongestPickup = 20f;
    private const float CharmCountPeriod = 0.5f;

    private readonly Dictionary<PlayMakerFSM, Gain> _granted = new Dictionary<PlayMakerFSM, Gain>();
    private readonly Dictionary<string, Waiting> _waiting = new Dictionary<string, Waiting>();
    private readonly List<Running> _running = new List<Running>();
    private readonly HashSet<PlayMakerFSM> _prepared = new HashSet<PlayMakerFSM>();
    private readonly CharmCount _charms = new CharmCount();
    private IClientAddonNetworkSender<PacketId> _sender;
    private INetClient _network;
    private ILog _log;
    private Hook _enterHook;
    private CountersPacket _latest;
    private uint _written;
    private int _sequence;
    private float _nextCharmCount;

    private sealed class Gain
    {
        public CounterValues Before;
        public uint Version;
    }

    private sealed class Waiting
    {
        public PlayMakerFSM Fsm;
        public FsmHold Hold;
        public CounterChange Change;
        public CounterSite Site;
        public DateTime SentAt;
    }

    private sealed class Running
    {
        public PlayMakerFSM Fsm;
        public string[] GainStates;
        public float Since;
        public bool PanelSeen;
    }

    /// <summary>The counter gain an item source brings when it is taken, or none.</summary>
    public static byte GainOf(string fsmName)
    {
        switch (fsmName)
        {
            case "Heart Container Control": return (byte)CounterOperation.MaskShard;
            case "Vessel Fragment Control": return (byte)CounterOperation.VesselFragment;
            case "Bottle Control": return (byte)CounterOperation.Grub;
            default: return SourcePacket.NoGain;
        }
    }

    public static CounterClient Attach(INetClient network, IClientAddonNetworkSender<PacketId> sender,
        IClientAddonNetworkReceiver<PacketId> receiver, ILog log)
    {
        var host = new GameObject("Sincroniza Shared Counters");
        DontDestroyOnLoad(host);
        CounterClient client = host.AddComponent<CounterClient>();
        client._network = network; client._sender = sender; client._log = log;
        try
        {
            client._enterHook = new Hook(typeof(FsmState).GetMethod(nameof(FsmState.OnEnter)),
                (Action<Action<FsmState>, FsmState>)client.OnEnter);
        }
        catch (Exception error)
        {
            log.Error($"Shared counters unavailable; gains stay local: {error}");
            return client;
        }
        receiver.RegisterPacketHandler<CountersPacket>(PacketId.Counters, client.Received);
        receiver.RegisterPacketHandler<CounterReplyPacket>(PacketId.CounterReply, client.Replied);
        UnityEngine.SceneManagement.SceneManager.sceneUnloaded += _ => client._prepared.RemoveWhere(fsm => fsm == null);
        return client;
    }

    /// <summary>
    /// A source was granted with its gain already applied by the server. A grub jar adds it as it is released, so the
    /// counters are written now; a shard or fragment adds it later, when its pickup reaches the panel.
    /// </summary>
    public void Granted(PlayMakerFSM fsm, CounterValues before, uint version)
    {
        if (before == null) return;
        if (fsm.FsmName == "Bottle Control")
        {
            Begin(fsm, before, version, "Shatter");
            return;
        }
        _granted[fsm] = new Gain { Before = before, Version = version };
    }

    private void OnEnter(Action<FsmState> original, FsmState state)
    {
        if (state.Fsm.Owner is PlayMakerFSM fsm && _prepared.Add(fsm))
        {
            try { Prepare(fsm); }
            catch (Exception error) { _log.Error($"Shared counter setup failed on {fsm.name}/{fsm.FsmName}; the gain stays local: {error}"); }
        }
        original(state);
    }

    private void Prepare(PlayMakerFSM fsm)
    {
        foreach (CounterSite site in CounterSite.For(fsm)) PrepareSite(fsm, site);
        FsmHold hold = null;
        switch (fsm.FsmName)
        {
            // The pickup state reads, adds and writes the shard; the panel it creates completes the mask.
            case "Heart Container Control":
            case "Vessel Fragment Control":
                hold = FsmHold.Install(fsm, "Get", "FINISHED", () => ReachedPickup(fsm, hold));
                break;
            // Each reward adds one to the rewards given and hands out the reward of that number.
            case "King Control":
                hold = FsmHold.Install(fsm, "Gift Anim", "FINISHED", () => ReachedReward(fsm, hold));
                break;
        }
    }

    // Every way into the state waits, since the change happens as it is entered.
    private void PrepareSite(PlayMakerFSM fsm, CounterSite site)
    {
        foreach (FsmState from in fsm.FsmStates.ToArray())
        {
            foreach (FsmTransition into in from.Transitions.Where(t => t.ToState == site.State).ToArray())
            {
                FsmHold hold = null;
                hold = FsmHold.Install(fsm, from.Name, into.EventName, () => ReachedSite(fsm, hold, site));
            }
        }
    }

    private void ReachedSite(PlayMakerFSM fsm, FsmHold hold, CounterSite site)
    {
        CounterChange change = site.ChangeOf(fsm);
        if (change == null || !_network.IsConnected) { hold.Release(); return; }
        // A place of the world keeps one identifier, so a second player there is given the same single change.
        string id = site.WorldWide ? $"{fsm.gameObject.scene.name}/{fsm.gameObject.name}/{site.State}" : $"{change.Operation}-{++_sequence}";
        Ask(fsm, hold, change, id, site);
    }

    private void ReachedPickup(PlayMakerFSM fsm, FsmHold hold)
    {
        if (_granted.TryGetValue(fsm, out Gain gain))
        {
            _granted.Remove(fsm);
            Begin(fsm, gain.Before, gain.Version, "UI");
            hold.Release();
            return;
        }
        // A source of the room was granted, or taken offline; only a bought shard has no source and asks here.
        bool bought = fsm.Fsm.GetState("Idle") == null;
        if (!bought || !_network.IsConnected)
        {
            if (bought) _log.Warn($"Counter gain from {fsm.name} taken offline; the game adds it locally.");
            hold.Release();
            return;
        }
        CounterOperation operation = fsm.FsmName == "Heart Container Control" ? CounterOperation.MaskShard : CounterOperation.VesselFragment;
        Ask(fsm, hold, new CounterChange(operation), $"{operation}-{++_sequence}");
    }

    private void ReachedReward(PlayMakerFSM fsm, FsmHold hold)
    {
        if (!_network.IsConnected) { hold.Release(); return; }
        Ask(fsm, hold, new CounterChange(CounterOperation.GrubReward), $"{CounterOperation.GrubReward}-{++_sequence}");
    }

    private void Ask(PlayMakerFSM fsm, FsmHold hold, CounterChange change, string id, CounterSite site = null)
    {
        _waiting[id] = new Waiting { Fsm = fsm, Hold = hold, Change = change, Site = site };
        Send(id, _waiting[id]);
    }

    private void Send(string id, Waiting waiting)
    {
        waiting.SentAt = DateTime.UtcNow;
        _log.Info($"Counter change {waiting.Change} ({id}) requested by {waiting.Fsm.name}.");
        _sender.SendEvent(PacketId.CounterRequest, new CounterRequestPacket
        {
            Id = id,
            WorldWide = waiting.Site?.WorldWide == true,
            Operation = (byte)waiting.Change.Operation,
            Field = (byte)waiting.Change.Field,
            Amount = (byte)waiting.Change.Amount,
        });
    }

    private void Replied(CounterReplyPacket packet)
    {
        if (!_waiting.TryGetValue(packet.Id, out Waiting waiting)) return;
        _waiting.Remove(packet.Id);
        if (waiting.Fsm == null || !waiting.Hold.IsHeld) return;
        if (packet.Accepted)
        {
            _log.Info($"Counter change {waiting.Change} ({packet.Id}) accepted, version {packet.Version}.");
            Begin(waiting.Fsm, packet.Before, packet.Version, RunningStates(waiting));
            // The door read its keys before asking the player and writes them back less one, so it must read these.
            FsmInt keys = waiting.Site?.KeysVariable == null ? null : waiting.Fsm.FsmVariables.FindFsmInt(waiting.Site.KeysVariable);
            if (keys != null) keys.Value = packet.Before[CounterField.SimpleKeys];
            waiting.Hold.Release();
            return;
        }
        // The counters cannot cover the change any more: another copy spent the item, or every reward due was given.
        string refused = waiting.Site?.RefusedState?.Invoke(waiting.Change) ?? "All Given";
        _log.Info($"Counter change {waiting.Change} ({packet.Id}) refused; {waiting.Fsm.name} goes to {refused}.");
        Write(packet.Before);
        _written = Math.Max(_written, packet.Version);
        waiting.Fsm.SetState(refused);
    }

    private static string[] RunningStates(Waiting waiting)
    {
        if (waiting.Site != null) return waiting.Site.RunningStates;
        return waiting.Change.Operation == CounterOperation.GrubReward ? new[] { "Activate Reward", "Final Reward?" } : new[] { "UI" };
    }

    private void Received(CountersPacket packet)
    {
        if (_latest != null && packet.Version <= _latest.Version) return;
        _latest = packet;
        if (Idle) WriteLatest();
    }

    private void Begin(PlayMakerFSM fsm, CounterValues before, uint version, params string[] gainStates)
    {
        Write(before);
        // The game's own change should bring this copy to the version of this change. The server's values of that
        // version are still written once the change is done, in case a branch of the game skipped it.
        _written = version - 1;
        _running.Add(new Running { Fsm = fsm, GainStates = gainStates, Since = Time.unscaledTime });
        _log.Info($"Counters before the gain written for {fsm.name}; the game adds it now (version {version}).");
    }

    private void Update()
    {
        foreach (KeyValuePair<string, Waiting> pair in _waiting.ToArray())
        {
            Waiting waiting = pair.Value;
            if (waiting.Fsm == null || !waiting.Hold.IsHeld) { _waiting.Remove(pair.Key); continue; }
            // A paid shard cannot go back to the shop, so the same request is sent again until it is answered.
            if (_network.IsConnected && DateTime.UtcNow - waiting.SentAt > Resend) Send(pair.Key, waiting);
        }
        _running.RemoveAll(Finished);
        // A granted shard whose room unloaded before its pickup reached the panel no longer holds updates back.
        foreach (PlayMakerFSM gone in _granted.Keys.Where(fsm => fsm == null).ToArray()) _granted.Remove(gone);
        if (Idle) WriteLatest();
        if (_network.IsConnected && Time.unscaledTime >= _nextCharmCount)
        {
            _charms.Refresh(_log);
            _nextCharmCount = Time.unscaledTime + CharmCountPeriod;
        }
    }

    // Nothing of this copy is between the server's answer and the game's own add.
    private bool Idle => _running.Count == 0 && _waiting.Count == 0 && _granted.Count == 0;

    private bool Finished(Running running)
    {
        if (running.Fsm == null || Time.unscaledTime - running.Since > LongestPickup) return true;
        string state = running.Fsm.ActiveStateName;
        if (FsmHold.IsWaitState(state)) return false;
        // A shard's pickup stays in its last state for good; its panel, which completes the mask, ends the gain.
        if (state == "UI")
        {
            GameObject panel = running.Fsm.FsmVariables.FindFsmGameObject("UI")?.Value;
            if (panel != null) running.PanelSeen = true;
            return running.PanelSeen && panel == null;
        }
        return !running.GainStates.Contains(state);
    }

    private void WriteLatest()
    {
        if (_latest == null || _latest.Version <= _written) return;
        Write(_latest.Values);
        _written = _latest.Version;
        _log.Info($"Shared counters updated to version {_latest.Version}.");
    }

    private static readonly FieldInfo[] Fields = CounterValues.Fields
        .Select(field => typeof(PlayerData).GetField(CounterValues.SaveName(field), BindingFlags.Public | BindingFlags.Instance))
        .ToArray();

    // Written straight into the fields, as an update from the network: the game's own write hooks would take them
    // for a local pickup, and the inventory refresh must see a new mask to add it to this player's health.
    private static void Write(CounterValues values)
    {
        PlayerData data = PlayerData.instance;
        if (data == null) return;
        foreach (CounterField field in CounterValues.Fields) Fields[(int)field].SetValue(data, values[field]);
    }
}
