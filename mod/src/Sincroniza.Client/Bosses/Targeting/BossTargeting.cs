using System;
using System.Linq;
using System.Collections.Generic;
using Hkmp.Api.Client.Networking;
using HutongGames.PlayMaker;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sincroniza.Client.Bosses.Targeting
{
    public sealed class BossTargeting
    {
        private readonly BossCatalog _catalog;
        private readonly TargetPlayers _players;
        private readonly INetClient _network;
        private readonly ILog _log;
        private readonly FsmTargetBinding _binding;
        private readonly HashSet<Fsm> _prepared = new HashSet<Fsm>();

        public BossTargeting(BossCatalog catalog, TargetPlayers players, INetClient network, ILog log)
        {
            _catalog = catalog;
            _players = players;
            _network = network;
            _log = log;
            _binding = new FsmTargetBinding(log);
        }

        public void Register()
        {
            try
            {
                _binding.Register(Prepare);
            }
            catch (Exception e)
            {
                // A PlayMaker without the hooked method leaves the bosses with their own aim and the rest of the mod running.
                _log.Error($"Target selection disabled: the state-entry hook could not be installed: {e}");
                return;
            }

            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += scene =>
            {
                _binding.RemoveScene(scene);
                _prepared.RemoveWhere(fsm => fsm.Owner == null || fsm.GameObject.scene == scene);
            };
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, _) => InstallIn(scene);
        }

        public void Refresh() => _binding.Refresh();

        private void InstallIn(Scene scene)
        {
            var targets = _catalog.InScene(scene.name).SelectMany(fight => fight.Targets).ToArray();
            if (targets.Length == 0) return;

            var machines = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlayMakerFSM>(true)).ToArray();
            foreach (var target in targets)
            {
                foreach (var fsm in machines.Where(machine => Matches(machine.gameObject.name, target.Object) && machine.FsmName == target.Fsm))
                {
                    Install(fsm, target);
                }
            }
        }

        private void Prepare(PlayMakerFSM fsm)
        {
            if (_prepared.Contains(fsm.Fsm)) return;
            // HKMP can instantiate a fresh template after scene loading, replacing the previously bound FSM.
            var target = _catalog.InScene(fsm.gameObject.scene.name).SelectMany(fight => fight.Targets)
                .FirstOrDefault(entry => Matches(fsm.gameObject.name, entry.Object) && entry.Fsm == fsm.FsmName);
            if (target != null)
            {
                Install(fsm, target);
            }
            else
            {
                // Replicas are bound too, as bosses are: their machines do not run, so the binding stays idle there.
                var ordinary = OrdinaryEnemyTarget.Describe(fsm);
                if (ordinary != null) _binding.Install(fsm, ordinary, () => ChooseTarget(fsm));
            }
            _prepared.Add(fsm.Fsm);
        }

        private void Install(PlayMakerFSM fsm, BossTarget target)
        {
            if (target.SelectStates.Any(state => fsm.Fsm.GetState(state) == null))
            {
                _log.Warn($"Target selection skipped on {target.Object} / {target.Fsm}: a preparation state is missing.");
            }
            else if (_binding.Install(fsm, target, () => ChooseTarget(fsm)))
            {
                _log.Info($"Target selection installed on {target.Object} / {target.Fsm}.");
            }
            else
            {
                _log.Warn($"Target selection skipped on {target.Object} / {target.Fsm}: no target references found.");
            }
            _prepared.Add(fsm.Fsm);
        }

        private GameObject ChooseTarget(PlayMakerFSM fsm)
        {
            var target = _network.IsConnected ? _players.Nearest(fsm.transform.position) : HeroController.instance?.gameObject;
            _log.Debug($"{fsm.gameObject.name} / {fsm.ActiveStateName}: selected {target?.name ?? "none"}.");
            return target;
        }

        // Projectiles and HKMP replicas are instantiated from scene objects or shared prefabs.
        private static bool Matches(string actual, string expected) => actual == expected || actual == expected + "(Clone)";
    }
}
