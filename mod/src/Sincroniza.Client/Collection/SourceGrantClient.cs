using System;
using System.Collections.Generic;
using System.Linq;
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
/// Asks the server before the game applies the pickup of an item source, so each source counts once however many
/// players touch it. The item's state machine waits at the transition into its pickup: when granted it goes on,
/// when denied the item leaves the room without its effect, and without an answer the item stays to be touched
/// again. Offline, the game's own pickup runs untouched.
/// </summary>
public sealed class SourceGrantClient : MonoBehaviour
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    private readonly PendingSources _pending = new PendingSources(Deadline);
    private readonly Dictionary<PlayMakerFSM, SourceKind> _installed = new Dictionary<PlayMakerFSM, SourceKind>();
    // The key is taken when the machine is prepared: a freed grub jar renames its object, and the key must not follow.
    private readonly Dictionary<PlayMakerFSM, (string, string)> _keys = new Dictionary<PlayMakerFSM, (string, string)>();
    private readonly HashSet<PlayMakerFSM> _failed = new HashSet<PlayMakerFSM>();
    private readonly Dictionary<(string, string), Held> _held = new Dictionary<(string, string), Held>();
    private IClientAddonNetworkSender<PacketId> _sender;
    private INetClient _network;
    private ILog _log;
    private CounterClient _counters;
    private Hook _enterHook;

    private sealed class Held
    {
        public PlayMakerFSM Fsm;
        public SourceKind Kind;
        public FsmHold Hold;
    }

    public static void Attach(IClientManager manager, INetClient network, IClientAddonNetworkSender<PacketId> sender,
        IClientAddonNetworkReceiver<PacketId> receiver, ILog log, CounterClient counters)
    {
        var host = new GameObject("Sincroniza Item Sources");
        DontDestroyOnLoad(host);
        SourceGrantClient client = host.AddComponent<SourceGrantClient>();
        client._network = network; client._sender = sender; client._log = log; client._counters = counters;
        try
        {
            client._enterHook = new Hook(typeof(FsmState).GetMethod(nameof(FsmState.OnEnter)),
                (Action<Action<FsmState>, FsmState>)client.OnEnter);
        }
        catch (Exception error)
        {
            log.Error($"Shared item pickups unavailable: {error}");
            Destroy(host);
            return;
        }
        receiver.RegisterPacketHandler<SourceReplyPacket>(PacketId.SourceReply, client.Replied);
        receiver.RegisterPacketHandler<SourcePacket>(PacketId.SourceTaken, client.Taken);
        manager.DisconnectEvent += client.Disconnected;
        UnityEngine.SceneManagement.SceneManager.sceneUnloaded += scene =>
        {
            foreach (PlayMakerFSM fsm in client._installed.Keys.Where(fsm => fsm == null || fsm.gameObject.scene == scene).ToArray())
            {
                client._installed.Remove(fsm);
                client._keys.Remove(fsm);
            }
            client._failed.RemoveWhere(fsm => fsm == null || fsm.gameObject.scene == scene);
        };
    }

    private void OnEnter(Action<FsmState> original, FsmState state)
    {
        if (state.Fsm.Owner is PlayMakerFSM fsm && !_installed.ContainsKey(fsm) && !_failed.Contains(fsm))
        {
            try { Prepare(fsm); }
            catch (Exception error)
            {
                if (_failed.Add(fsm)) _log.Error($"Item source setup failed on {fsm.name}/{fsm.FsmName}; native pickup still runs: {error}");
            }
        }
        original(state);
        if (state.Fsm.Owner is PlayMakerFSM owner && _installed.TryGetValue(owner, out SourceKind kind) && state.Name == kind.Removal)
            Removed(owner, kind, state.Fsm.PreviousActiveState?.Name);
    }

    // HKMP also moves a loaded item to its taken state when another player's pickup reaches this game. A shiny
    // moved there while the hero kneels must still hand control back, and a request waiting here is settled.
    private void Removed(PlayMakerFSM fsm, SourceKind kind, string previous)
    {
        (string, string) key = Key(fsm);
        bool waiting = _held.TryGetValue(key, out Held held) && held.Fsm == fsm;
        if (waiting)
        {
            _held.Remove(key);
            _pending.Answer(key.Item1, key.Item2, false);
            _log.Info($"Item source {key.Item1}/{key.Item2}: taken by another player while this copy waited; removed here without its effect.");
        }
        // A machine moved straight to its removal state may not record where it came from, so the wait counts too.
        if (kind.Inspects && (waiting || previous == "Hero Down" || FsmHold.IsWaitState(previous) || Inspecting(fsm)))
        {
            EndInspection(fsm);
            _log.Info($"Item source {key.Item1}/{key.Item2}: inspection ended; the knight has its control back.");
        }
    }

    private void Prepare(PlayMakerFSM fsm)
    {
        SourceKind kind = SourceKind.All.FirstOrDefault(k => k.FsmName == fsm.FsmName);
        if (kind == null) return;
        foreach (string evt in kind.CommitEvents)
        {
            FsmHold hold = null;
            hold = FsmHold.Install(fsm, kind.CommitFrom, evt, () => Reached(fsm, kind, hold), kind.Rearm);
            if (hold == null) _log.Warn($"Item source {Key(fsm)} has no {kind.CommitFrom}/{evt}; that pickup is not shared.");
        }
        _installed[fsm] = kind;
        _keys[fsm] = (fsm.gameObject.scene.name, fsm.gameObject.name);
    }

    private void Reached(PlayMakerFSM fsm, SourceKind kind, FsmHold hold)
    {
        if (!_network.IsConnected) { hold.Release(); return; }
        // The game cancels this pickup by itself, so nothing is asked and nothing is taken.
        if (kind.Guard != null && fsm.FsmVariables.FindFsmBool(kind.Guard)?.Value == false) { hold.Release(); return; }
        (string scene, string id) = Key(fsm);
        _held[(scene, id)] = new Held { Fsm = fsm, Kind = kind, Hold = hold };
        _pending.Ask(scene, id, DateTime.UtcNow);
        _log.Info($"Item source {scene}/{id}: requested.");
        _sender.SendEvent(PacketId.SourceRequest, new SourcePacket { Scene = scene, Id = id, Gain = CounterClient.GainOf(kind.FsmName) });
    }

    private void Replied(SourceReplyPacket packet)
    {
        SourceOutcome outcome = _pending.Answer(packet.Scene, packet.Id, packet.Granted);
        if (!_held.TryGetValue((packet.Scene, packet.Id), out Held held) || outcome == SourceOutcome.Ignore) return;
        _held.Remove((packet.Scene, packet.Id));
        if (held.Fsm == null || !held.Hold.IsHeld) return;
        if (outcome == SourceOutcome.Apply)
        {
            _log.Info($"Item source {packet.Scene}/{packet.Id}: granted; the pickup goes on.");
            _counters?.Granted(held.Fsm, packet.Before, packet.Version);
            held.Hold.Release();
            return;
        }
        _log.Info($"Item source {packet.Scene}/{packet.Id}: denied; removed here without its effect.");
        Remove(held.Fsm, held.Kind);
        if (held.Kind.Inspects) EndInspection(held.Fsm);
    }

    private void Taken(SourcePacket packet)
    {
        if (_pending.Taken(packet.Scene, packet.Id) == SourceOutcome.Ignore) return;
        foreach (KeyValuePair<PlayMakerFSM, SourceKind> pair in _installed.ToArray())
        {
            PlayMakerFSM fsm = pair.Key;
            if (fsm == null || Key(fsm) != (packet.Scene, packet.Id)) continue;
            string state = fsm.ActiveStateName;
            if (pair.Value.Loading.Contains(state)) MarkTaken(fsm);
            else if (pair.Value.Available.Contains(state))
            {
                _log.Info($"Item source {packet.Scene}/{packet.Id} was taken by another player; removed here.");
                Remove(fsm, pair.Value);
                if (pair.Value.Inspects && (state == "Hero Down" || Inspecting(fsm))) EndInspection(fsm);
            }
        }
    }

    private void Update()
    {
        foreach ((string, string) key in _pending.Expire(DateTime.UtcNow)) GiveUp(key, "no answer in time");
    }

    private void Disconnected()
    {
        foreach ((string, string) key in _pending.Abandon()) GiveUp(key, "connection lost");
    }

    private void GiveUp((string, string) key, string reason)
    {
        if (!_held.TryGetValue(key, out Held held)) return;
        _held.Remove(key);
        if (held.Fsm == null || !held.Hold.IsHeld) return;
        _log.Warn($"Item source {key.Item1}/{key.Item2}: {reason}; the item stays in the room.");
        if (held.Kind.Inspects) EndInspection(held.Fsm);
        held.Hold.Rearm();
    }

    private static void Remove(PlayMakerFSM fsm, SourceKind kind)
    {
        MarkTaken(fsm);
        // Entering the removal state ends a shiny's inspection too, through the state entry hook above.
        fsm.SetState(kind.Removal);
    }

    private static void MarkTaken(PlayMakerFSM fsm)
    {
        FsmBool activated = fsm.FsmVariables.FindFsmBool("Activated");
        if (activated != null) activated.Value = true;
    }

    // States of the inspection region in which the knight still has control: the inspection has not started.
    private static readonly HashSet<string> NotInspecting = new HashSet<string>
        { "Init", "Out Of Range", "In Range", "Cancel Frame", "Uninspectable Frame" };

    // The inspection takes control and walks the knight to the item before the shiny leaves Idle, so an item taken
    // by another player in that moment leaves Idle with the knight already kneeling or walking to it.
    private static bool Inspecting(PlayMakerFSM fsm)
    {
        GameObject region = fsm.FsmVariables.FindFsmGameObject("Inspect Region")?.Value;
        PlayMakerFSM inspect = region == null ? null : region.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "inspect");
        return inspect != null && !NotInspecting.Contains(inspect.ActiveStateName);
    }

    // The inspection region is a child of the shiny and is destroyed with it, often before it can run its own
    // Regain Control state. Its actions are repeated here so the knight is never left kneeling.
    private static void EndInspection(PlayMakerFSM fsm)
    {
        GameObject region = fsm.FsmVariables.FindFsmGameObject("Inspect Region")?.Value;
        PlayMakerFSM inspect = region == null ? null : region.GetComponents<PlayMakerFSM>().FirstOrDefault(f => f.FsmName == "inspect");
        inspect?.SendEvent("END INSPECT");
        HeroController hero = HeroController.instance;
        if (hero == null) return;
        hero.RegainControl();
        hero.StartAnimationControl();
        PlayerData.instance.SetBool(nameof(PlayerData.disablePause), false);
    }

    private (string, string) Key(PlayMakerFSM fsm) =>
        _keys.TryGetValue(fsm, out (string, string) key) ? key : (fsm.gameObject.scene.name, fsm.gameObject.name);
}
