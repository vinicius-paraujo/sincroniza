using Sincroniza.Client.StateMachines;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HutongGames.PlayMaker;
using MonoMod.RuntimeDetour;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sincroniza.Client.Bosses.Targeting;

public sealed class FsmTargetBinding
{
    public const string VariableName = "Sincroniza Target";
    private readonly Dictionary<FsmState, Action> _selections = new Dictionary<FsmState, Action>();
    private readonly Dictionary<Fsm, Action> _refresh = new Dictionary<Fsm, Action>();
    // Ordinary enemies can stay in one state for a whole chase, so they also choose again while they run.
    private readonly Dictionary<Fsm, Action> _periodic = new Dictionary<Fsm, Action>();
    private readonly HashSet<FsmState> _failed = new HashSet<FsmState>();
    // Machines whose variable holds a target chosen here. A new variable starts on the local knight only so that no
    // action reads an empty reference; that placeholder is kept to tell it from a target written by the previous
    // scene host, which reaches an original bound before this client took it over.
    private readonly HashSet<Fsm> _chosen = new HashSet<Fsm>();
    private readonly Dictionary<Fsm, GameObject> _placeholders = new Dictionary<Fsm, GameObject>();
    private readonly ILog _log;
    private Hook _enterHook;
    private Action<PlayMakerFSM> _prepare;

    public FsmTargetBinding(ILog log)
    {
        _log = log;
    }

    public void Register(Action<PlayMakerFSM> prepare)
    {
        _prepare = prepare;
        // HKMP addresses actions by index, so inserting a selection action would corrupt its network references.
        _enterHook = new Hook(typeof(FsmState).GetMethod(nameof(FsmState.OnEnter)),
            (Action<Action<FsmState>, FsmState>)OnEnter);
    }

    public void RemoveScene(Scene scene)
    {
        FsmState[] removed = _selections.Keys.Where(state => state.Fsm.Owner == null || state.Fsm.GameObject.scene == scene).ToArray();
        foreach (FsmState state in removed) _selections.Remove(state);
        foreach (Fsm fsm in _refresh.Keys.Where(fsm => fsm.Owner == null || fsm.GameObject.scene == scene).ToArray()) _refresh.Remove(fsm);
        foreach (Fsm fsm in _periodic.Keys.Where(fsm => fsm.Owner == null || fsm.GameObject.scene == scene).ToArray()) _periodic.Remove(fsm);
        _failed.RemoveWhere(state => state.Fsm.Owner == null || state.Fsm.GameObject.scene == scene);
        _chosen.RemoveWhere(fsm => fsm.Owner == null || fsm.GameObject.scene == scene);
        foreach (Fsm fsm in _placeholders.Keys.Where(fsm => fsm.Owner == null || fsm.GameObject.scene == scene).ToArray()) _placeholders.Remove(fsm);
    }

    public bool Install(PlayMakerFSM fsm, BossTarget description, Func<GameObject> choose, bool periodic = false)
    {
        // Sleeping bosses may not have resolved their serialized action parameters yet.
        MachinePreprocessing.EnsurePreprocessed(fsm);
        FsmGameObject existing = fsm.FsmVariables.FindFsmGameObject(VariableName);
        // A variable that is already there was filled by the previous scene host's choice.
        if (existing?.Value != null) _chosen.Add(fsm.Fsm);
        FsmGameObject target = existing ?? new FsmGameObject { Name = VariableName, Value = HeroController.instance?.gameObject };
        if (existing == null) _placeholders[fsm.Fsm] = target.Value;
        var references = new HashSet<string>(description.Variables, StringComparer.Ordinal);
        var selectionStates = new HashSet<string>(description.SelectStates, StringComparer.Ordinal);
        int bound = 0;

        foreach (FsmState state in fsm.Fsm.States)
        {
            foreach (FsmStateAction action in state.Actions) bound += Bind(action, references, target);
        }
        if (bound == 0) return false;

        _refresh[fsm.Fsm] = () => Select(fsm.Fsm, target, choose());
        if (periodic) _periodic[fsm.Fsm] = _refresh[fsm.Fsm];
        foreach (FsmState state in fsm.Fsm.States)
        {
            if (selectionStates.Contains(state.Name))
            {
                _selections[state] = () => Select(fsm.Fsm, target, choose());
            }
        }

        if (fsm.FsmVariables.FindFsmGameObject(VariableName) == null)
        {
            fsm.FsmVariables.GameObjectVariables = fsm.FsmVariables.GameObjectVariables.Concat(new[] { target }).ToArray();
        }
        return true;
    }

    /// <summary>The target this machine chose last, or null before its first choice.</summary>
    public GameObject CurrentOf(PlayMakerFSM fsm)
    {
        GameObject value = fsm.FsmVariables.FindFsmGameObject(VariableName)?.Value;
        if (value == null || _chosen.Contains(fsm.Fsm)) return value;
        return _placeholders.TryGetValue(fsm.Fsm, out GameObject placeholder) && value == placeholder ? null : value;
    }

    /// <summary>Chooses again for every running ordinary enemy, whatever state it is in.</summary>
    public void RefreshRunning()
    {
        foreach (KeyValuePair<Fsm, Action> entry in _periodic.ToArray())
        {
            if (entry.Key.Owner == null || entry.Key.GameObject == null)
            {
                _periodic.Remove(entry.Key);
                continue;
            }
            // A replica's machine does not run; its variable says nothing until it is taken over.
            if (!(entry.Key.Owner is PlayMakerFSM owner) || !owner.enabled || !owner.gameObject.activeInHierarchy) continue;
            try { entry.Value(); }
            catch (Exception e) { _log.Error($"Could not choose again on {entry.Key.GameObjectName}: {e}"); }
        }
    }

    // A departing target must be replaced even when the current attack has not reached another preparation state.
    public void Refresh()
    {
        foreach (KeyValuePair<Fsm, Action> entry in _refresh.ToArray())
        {
            if (entry.Key.Owner == null || entry.Key.GameObject == null)
            {
                _refresh.Remove(entry.Key);
                continue;
            }
            try { entry.Value(); }
            catch (Exception e) { _log.Error($"Could not replace target on {entry.Key.GameObjectName}: {e}"); }
        }
    }

    private static int Bind(FsmStateAction action, HashSet<string> references, FsmGameObject target)
    {
        int bound = 0;
        foreach (FieldInfo field in action.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
        {
            object value = field.GetValue(action);
            if (value is FsmGameObject variable && references.Contains(variable.Name))
            {
                // Replacing the reference leaves the global Hero and unrelated FSMs untouched.
                field.SetValue(action, target);
                bound++;
            }
            else if (value is FsmOwnerDefault owner && owner.OwnerOption == OwnerDefaultOption.SpecifyGameObject
                && owner.GameObject != null && references.Contains(owner.GameObject.Name))
            {
                field.SetValue(action, new FsmOwnerDefault { OwnerOption = owner.OwnerOption, GameObject = target });
                bound++;
            }
        }
        return bound;
    }

    // With nobody eligible the attack keeps its last target; the boss's own actions do not expect an empty
    // reference, and the local knight is what HKMP would aim at without Sincroniza.
    private void Select(Fsm fsm, FsmGameObject target, GameObject chosen)
    {
        if (chosen != null)
        {
            target.Value = chosen;
            _chosen.Add(fsm);
        }
        else if (target.Value == null)
        {
            target.Value = HeroController.instance?.gameObject;
        }
    }

    // This runs for every state of every FSM in the game, so a failure here must never stop the state itself.
    private void OnEnter(Action<FsmState> original, FsmState state)
    {
        try
        {
            if (state.Fsm.Owner is PlayMakerFSM owner) _prepare(owner);
            if (_selections.TryGetValue(state, out Action select)) select();
        }
        catch (Exception e)
        {
            if (_failed.Add(state))
            {
                _log.Error($"Target selection failed on {state.Fsm.GameObjectName} / {state.Name}; the state runs unchanged: {e}");
            }
        }

        original(state);
    }
}
