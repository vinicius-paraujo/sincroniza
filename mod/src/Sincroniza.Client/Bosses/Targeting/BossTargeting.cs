using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Client.Networking;
using HutongGames.PlayMaker;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sincroniza.Client.Bosses.Targeting;

public sealed class BossTargeting
{
    private readonly BossCatalog _catalog;
    private readonly TargetPlayers _players;
    private readonly INetClient _network;
    private readonly ILog _log;
    private readonly FsmTargetBinding _binding;
    private readonly HashSet<Fsm> _prepared = new HashSet<Fsm>();
    private const float RunningInterval = 0.5f;
    // The previous host's targets are written while the entities are taken over; choosing a moment later keeps them
    // from overwriting the choice.
    private const float TakeOverDelay = 0.1f;
    private readonly Func<bool> _isSceneHost;
    private float _nextRunningChoice;
    private bool _wasSceneHost;
    private float _takeOverChoice = -1;

    public BossTargeting(BossCatalog catalog, TargetPlayers players, INetClient network, Func<bool> isSceneHost, ILog log)
    {
        _isSceneHost = isSceneHost;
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
        Modding.ModHooks.HeroUpdateHook += ChooseWhileRunning;
    }

    public void Refresh() => _binding.Refresh();

    private void ChooseWhileRunning()
    {
        if (!_network.IsConnected) return;
        ChooseOnTakeOver();
        if (Time.unscaledTime < _nextRunningChoice) return;
        _nextRunningChoice = Time.unscaledTime + RunningInterval;
        _binding.RefreshRunning();
    }

    private void InstallIn(Scene scene)
    {
        BossTarget[] targets = _catalog.InScene(scene.name).SelectMany(fight => fight.Targets).ToArray();
        if (targets.Length == 0) return;

        PlayMakerFSM[] machines = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlayMakerFSM>(true)).ToArray();
        foreach (BossTarget target in targets)
        {
            foreach (PlayMakerFSM fsm in machines.Where(machine => Matches(machine.gameObject.name, target.Object) && machine.FsmName == target.Fsm))
            {
                Install(fsm, target);
            }
        }
    }

    private void Prepare(PlayMakerFSM fsm)
    {
        if (_prepared.Contains(fsm.Fsm)) return;
        // HKMP can instantiate a fresh template after scene loading, replacing the previously bound FSM.
        BossTarget target = _catalog.InScene(fsm.gameObject.scene.name).SelectMany(fight => fight.Targets)
            .FirstOrDefault(entry => Matches(fsm.gameObject.name, entry.Object) && entry.Fsm == fsm.FsmName);
        if (target != null)
        {
            Install(fsm, target);
        }
        else
        {
            // Replicas are bound too, as bosses are: their machines do not run, so the binding stays idle there.
            BossTarget ordinary = OrdinaryEnemyTarget.Describe(fsm);
            if (ordinary != null) _binding.Install(fsm, ordinary, () => ChooseTarget(fsm, keepCurrent: true), periodic: true);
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

    // A host that dies hands the room over at once, and the target it last sent can be its own knight, now a
    // spectator. Every bound machine chooses again when this client takes the room: an ordinary enemy keeps a target
    // that is still eligible, and drops one that is not; a boss takes the nearest player, as at its next attack.
    private void ChooseOnTakeOver()
    {
        bool host = _isSceneHost();
        if (host && !_wasSceneHost) _takeOverChoice = Time.unscaledTime + TakeOverDelay;
        _wasSceneHost = host;
        if (_takeOverChoice < 0 || Time.unscaledTime < _takeOverChoice) return;
        _takeOverChoice = -1;
        if (!host) return;
        _log.Info("Scene host taken over: every bound enemy chooses its target again.");
        _binding.Refresh();
    }

    // Bosses choose only in the states that prepare an attack, so they take the nearest player each time. Ordinary
    // enemies choose on every state entry and twice a second, and keep their target until another player is clearly
    // nearer; the previous scene host's target reaches a new one through the same variable.
    private GameObject ChooseTarget(PlayMakerFSM fsm, bool keepCurrent = false)
    {
        GameObject current = keepCurrent ? _binding.CurrentOf(fsm) : null;
        GameObject target;
        if (!_network.IsConnected) target = HeroController.instance?.gameObject;
        else if (keepCurrent) target = _players.KeepingCurrent(fsm.transform.position, current);
        else target = _players.Nearest(fsm.transform.position);
        // Ordinary enemies choose often; only a change of target is worth a line.
        if (!keepCurrent || target != current) _log.Debug($"{fsm.gameObject.name} / {fsm.ActiveStateName}: selected {target?.name ?? "none"}.");
        return target;
    }

    // Projectiles and HKMP replicas are instantiated from scene objects or shared prefabs.
    private static bool Matches(string actual, string expected) => actual == expected || actual == expected + "(Clone)";
}
