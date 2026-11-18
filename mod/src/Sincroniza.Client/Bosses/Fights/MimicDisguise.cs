using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Client.Networking;
using HutongGames.PlayMaker;
using MonoMod.RuntimeDetour;
using Sincroniza.Client.Visuals;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Sincroniza.Client.Bosses.Fights
{
    /// <summary>
    /// Dresses the knights a boss poses as, such as Nosk's, as a player the server draws, with that player's look
    /// and name, and makes a mimic set off in one game go in every game of the room at once. Every player sees the
    /// same mimic; a game alone keeps the game's own.
    /// </summary>
    public sealed class MimicDisguise
    {
        private const string Machine = "Control";
        // The states a mimic's trigger leads to: it runs off, or it simply vanishes.
        private static readonly string[] Appearances = { "Run", "Disappear" };

        private readonly Dictionary<string, List<MimicSpot>> _byScene;
        private readonly IClientAddonNetworkSender<PacketId> _sender;
        private readonly INetClient _network;
        private readonly VisualSheets _sheets;
        private readonly ILog _log;
        private readonly HashSet<string> _following = new HashSet<string>(StringComparer.Ordinal);
        private Hook _enterHook;

        public MimicDisguise(BossCatalog fights, IClientAddonNetworkSender<PacketId> sender, IClientAddonNetworkReceiver<PacketId> receiver,
            INetClient network, VisualSheets sheets, ILog log)
        {
            _byScene = fights.All.SelectMany(fight => fight.Mimics).GroupBy(spot => spot.Scene)
                .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
            _sender = sender; _network = network; _sheets = sheets; _log = log;
            receiver.RegisterPacketHandler<MimicAssignPacket>(PacketId.MimicAssign, Dress);
            receiver.RegisterPacketHandler<MimicAppearPacket>(PacketId.MimicAppear, Follow);
        }

        public void Register()
        {
            if (_byScene.Count == 0) return;
            UnitySceneManager.sceneLoaded += (scene, _) => Ask(scene);
            try
            {
                _enterHook = new Hook(typeof(FsmState).GetMethod(nameof(FsmState.OnEnter)), (Action<Action<FsmState>, FsmState>)Entered);
            }
            catch (Exception e)
            {
                _log.Error($"Mimic appearances cannot be shared: {e}");
            }
        }

        private void Ask(Scene scene)
        {
            if (!_network.IsConnected || !_byScene.TryGetValue(scene.name, out var spots)) return;
            _sender.SendSingleData(PacketId.MimicRequest, new MimicRequestPacket { Scene = scene.name, Objects = spots.Select(spot => spot.Object).ToList() });
        }

        private void Dress(MimicAssignPacket packet)
        {
            try
            {
                var body = Find(packet.Scene, packet.Object);
                if (body == null) return;
                if (_sheets != null) VisualBody.Apply(body, _sheets, packet.Visual);
                MimicName.Show(body, packet.Name);
                _log.Info($"Mimic {packet.Object} in {packet.Scene} poses as player {packet.Player}.");
            }
            catch (Exception e)
            {
                _log.Error($"Dressing mimic {packet.Object} failed: {e}");
            }
        }

        // Only a mimic set off by this game's own knight is announced; one it was told about is not sent back.
        private void Entered(Action<FsmState> original, FsmState state)
        {
            original(state);
            try
            {
                if (state.Fsm.Name != Machine || !Appearances.Contains(state.Name)) return;
                var body = state.Fsm.GameObject;
                if (body == null || !_byScene.TryGetValue(body.scene.name, out var spots) || spots.All(spot => spot.Object != body.name)) return;
                var key = body.scene.name + "/" + body.name;
                if (_following.Remove(key) || !_network.IsConnected) return;
                _sender.SendCollectionData(PacketId.MimicAppear, new MimicAppearPacket { Scene = body.scene.name, Object = body.name, State = state.Name });
            }
            catch (Exception e)
            {
                _log.Error($"Announcing a mimic failed: {e}");
            }
        }

        private void Follow(MimicAppearPacket packet)
        {
            try
            {
                var body = Find(packet.Scene, packet.Object);
                var machine = body?.GetComponents<PlayMakerFSM>().FirstOrDefault(fsm => fsm.FsmName == Machine);
                // A mimic this game already set off, or one gone with the room, is left as it is.
                if (machine == null || Appearances.Contains(machine.ActiveStateName) || !Appearances.Contains(packet.State)) return;
                _following.Add(packet.Scene + "/" + packet.Object);
                machine.SetState(packet.State);
                _log.Info($"Player {packet.Player} set off mimic {packet.Object}; it goes here too.");
            }
            catch (Exception e)
            {
                _log.Error($"Following a mimic failed: {e}");
            }
        }

        private static GameObject Find(string sceneName, string name)
        {
            var scene = UnitySceneManager.GetSceneByName(sceneName);
            if (!scene.IsValid() || !scene.isLoaded) return null;
            return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(child => child.name == name)?.gameObject;
        }
    }
}
