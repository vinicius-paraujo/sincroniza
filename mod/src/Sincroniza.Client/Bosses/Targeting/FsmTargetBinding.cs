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

namespace Sincroniza.Client.Bosses.Targeting
{
    public sealed class FsmTargetBinding
    {
        public const string VariableName = "Sincroniza Target";
        private readonly Dictionary<FsmState, Action> _selections = new Dictionary<FsmState, Action>();
        private readonly Dictionary<Fsm, Action> _refresh = new Dictionary<Fsm, Action>();
        private readonly HashSet<FsmState> _failed = new HashSet<FsmState>();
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
            var removed = _selections.Keys.Where(state => state.Fsm.Owner == null || state.Fsm.GameObject.scene == scene).ToArray();
            foreach (var state in removed) _selections.Remove(state);
            foreach (var fsm in _refresh.Keys.Where(fsm => fsm.Owner == null || fsm.GameObject.scene == scene).ToArray()) _refresh.Remove(fsm);
            _failed.RemoveWhere(state => state.Fsm.Owner == null || state.Fsm.GameObject.scene == scene);
        }

        public bool Install(PlayMakerFSM fsm, BossTarget description, Func<GameObject> choose)
        {
            // Sleeping bosses may not have resolved their serialized action parameters yet.
            if (!fsm.Fsm.Preprocessed) fsm.Preprocess();
            var target = fsm.FsmVariables.FindFsmGameObject(VariableName)
                ?? new FsmGameObject { Name = VariableName, Value = HeroController.instance?.gameObject };
            var references = new HashSet<string>(description.Variables, StringComparer.Ordinal);
            var selectionStates = new HashSet<string>(description.SelectStates, StringComparer.Ordinal);
            var bound = 0;

            foreach (var state in fsm.Fsm.States)
            {
                foreach (var action in state.Actions) bound += Bind(action, references, target);
            }
            if (bound == 0) return false;

            _refresh[fsm.Fsm] = () => Select(target, choose());
            foreach (var state in fsm.Fsm.States)
            {
                if (selectionStates.Contains(state.Name))
                {
                    _selections[state] = () => Select(target, choose());
                }
            }

            if (fsm.FsmVariables.FindFsmGameObject(VariableName) == null)
            {
                fsm.FsmVariables.GameObjectVariables = fsm.FsmVariables.GameObjectVariables.Concat(new[] { target }).ToArray();
            }
            return true;
        }

        // A departing target must be replaced even when the current attack has not reached another preparation state.
        public void Refresh()
        {
            foreach (var entry in _refresh.ToArray())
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
            var bound = 0;
            foreach (var field in action.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                var value = field.GetValue(action);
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
        private static void Select(FsmGameObject target, GameObject chosen)
        {
            if (chosen != null)
            {
                target.Value = chosen;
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
                if (_selections.TryGetValue(state, out var select)) select();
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
}
