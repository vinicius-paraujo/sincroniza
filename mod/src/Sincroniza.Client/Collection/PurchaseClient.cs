using System;
using System.Collections.Generic;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using HutongGames.PlayMaker;
using MonoMod.RuntimeDetour;
using Sincroniza.Client.StateMachines;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Client.Collection;

/// <summary>
/// Asks the server before this copy buys an item a shop sells once, so two players with the shop open cannot both
/// buy it. The purchase waits after the player confirms and before anything is paid: when granted it goes on as the
/// game's own, when denied or unanswered it ends as if the player had declined, with nothing paid. Offline, and for
/// items the shop sells again and again, the game's own purchase runs untouched.
/// </summary>
public sealed class PurchaseClient : MonoBehaviour
{
    private const string Confirm = "Confirm Control";
    // The player's choice is a dialog; an answer slower than this ends the purchase rather than leave it waiting.
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    private readonly Dictionary<(string, string), Waiting> _waiting = new Dictionary<(string, string), Waiting>();
    private readonly HashSet<PlayMakerFSM> _prepared = new HashSet<PlayMakerFSM>();
    private IClientAddonNetworkSender<PacketId> _sender;
    private INetClient _network;
    private ILog _log;
    private Hook _enterHook;

    private sealed class Waiting
    {
        public PlayMakerFSM Fsm;
        public FsmHold Hold;
        public DateTime SentAt;
    }

    public static void Attach(IClientManager manager, INetClient network, IClientAddonNetworkSender<PacketId> sender,
        IClientAddonNetworkReceiver<PacketId> receiver, ILog log)
    {
        var host = new GameObject("Sincroniza Shop Purchases");
        DontDestroyOnLoad(host);
        PurchaseClient client = host.AddComponent<PurchaseClient>();
        client._network = network; client._sender = sender; client._log = log;
        try
        {
            client._enterHook = new Hook(typeof(FsmState).GetMethod(nameof(FsmState.OnEnter)),
                (Action<Action<FsmState>, FsmState>)client.OnEnter);
        }
        catch (Exception error)
        {
            log.Error($"Shared shop purchases unavailable: {error}");
            Destroy(host);
            return;
        }
        receiver.RegisterPacketHandler<PurchaseReplyPacket>(PacketId.PurchaseReply, client.Replied);
        manager.DisconnectEvent += () =>
        {
            foreach ((string, string) key in new List<(string, string)>(client._waiting.Keys)) client.Decline(key, "connection lost");
        };
        UnityEngine.SceneManagement.SceneManager.sceneUnloaded += _ => client._prepared.RemoveWhere(fsm => fsm == null);
    }

    private void OnEnter(Action<FsmState> original, FsmState state)
    {
        if (state.Fsm.Owner is PlayMakerFSM fsm && fsm.FsmName == Confirm && _prepared.Add(fsm))
        {
            try
            {
                // A shop that buys from the player answers "yes" here; one that sells answers "no" and then charges.
                FsmHold hold = null;
                hold = FsmHold.Install(fsm, "Trinket?", "NO", () => Reached(fsm, hold));
            }
            catch (Exception error) { _log.Error($"Shop purchase setup failed on {fsm.name}; the purchase stays local: {error}"); }
        }
        original(state);
    }

    private void Reached(PlayMakerFSM fsm, FsmHold hold)
    {
        string item = fsm.FsmVariables.FindFsmString("PD Bool Name")?.Value;
        if (!_network.IsConnected || string.IsNullOrEmpty(item)) { hold.Release(); return; }
        (string, string) key = (fsm.gameObject.scene.name, item);
        _waiting[key] = new Waiting { Fsm = fsm, Hold = hold, SentAt = DateTime.UtcNow };
        _log.Info($"Purchase of {item} at {key.Item1}: requested.");
        _sender.SendEvent(PacketId.PurchaseRequest, new PurchasePacket { Scene = key.Item1, Item = item });
    }

    private void Replied(PurchaseReplyPacket packet)
    {
        (string, string) key = (packet.Scene, packet.Item);
        if (!_waiting.TryGetValue(key, out Waiting waiting)) return;
        if (!packet.Granted) { Decline(key, "bought by another player"); return; }
        _waiting.Remove(key);
        if (waiting.Fsm == null || !waiting.Hold.IsHeld) return;
        _log.Info($"Purchase of {packet.Item} at {packet.Scene}: granted; the purchase goes on.");
        waiting.Hold.Release();
    }

    private void Update()
    {
        foreach (KeyValuePair<(string, string), Waiting> pair in new List<KeyValuePair<(string, string), Waiting>>(_waiting))
        {
            if (DateTime.UtcNow - pair.Value.SentAt > Deadline) Decline(pair.Key, "no answer in time");
        }
    }

    // Nothing was paid yet, so the shop returns to its list as when the player says no.
    private void Decline((string, string) key, string reason)
    {
        if (!_waiting.TryGetValue(key, out Waiting waiting)) return;
        _waiting.Remove(key);
        if (waiting.Fsm == null || !waiting.Hold.IsHeld) return;
        _log.Info($"Purchase of {key.Item2} at {key.Item1}: {reason}; nothing paid.");
        waiting.Fsm.SetState("Reset");
    }
}
