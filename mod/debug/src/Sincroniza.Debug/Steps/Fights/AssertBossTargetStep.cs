using System.Linq;
using System.Reflection;
using HutongGames.PlayMaker;
using Sincroniza.Client.Bosses.Targeting;
using Sincroniza.Client.Session;
using Sincroniza.Core.Session;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    public sealed class AssertBossTargetStep : IStep
    {
        private readonly string _object;
        private readonly string _fsm;
        private readonly string _state;
        private readonly string _expected;
        private readonly string _remoteStatus;

        public AssertBossTargetStep(string obj, string fsm, string state, string expected, string remoteStatus)
        {
            _object = obj;
            _fsm = fsm;
            _state = state;
            _expected = expected;
            _remoteStatus = remoteStatus;
        }

        public string Description => $"assert {_object} / {_state} targets {_expected}";
        public void Start() { }

        public StepResult Poll()
        {
            var manager = HkmpMenu.Find().ClientManager;
            var combat = Object.FindObjectOfType<CombatPlayers>();
            var remote = manager.Players.FirstOrDefault();
            if (!string.IsNullOrEmpty(_remoteStatus))
            {
                if (remote == null || combat.StatusOf(remote.Id).ToString() != _remoteStatus)
                {
                    return StepResult.Waiting($"remote status {(remote == null ? "absent" : combat.StatusOf(remote.Id).ToString())}");
                }
            }

            var fsm = Object.FindObjectsOfType<PlayMakerFSM>(true)
                .FirstOrDefault(f => f.gameObject.name == _object && f.FsmName == _fsm);
            var state = fsm?.Fsm.GetState(_state);
            if (state == null) return StepResult.Waiting("waiting for the boss preparation and its additive scene");
            var target = fsm.FsmVariables.FindFsmGameObject(FsmTargetBinding.VariableName);
            if (target == null) return StepResult.Failed("target binding not installed");

            var globalHero = FsmVariables.GlobalVariables.FindFsmGameObject("Hero");
            var before = globalHero?.Value;
            var referencesBefore = References(fsm).ToArray();
            var boundBefore = referencesBefore.Count(value => ReferenceEquals(value, target));
            var enabled = state.Actions.Select(action => action.Enabled).ToArray();
            try
            {
                // Suppress attack side effects while exercising the real state-entry hook on its original actions.
                foreach (var action in state.Actions) action.Enabled = false;
                state.OnEnter();
            }
            finally
            {
                for (var i = 0; i < enabled.Length; i++) state.Actions[i].Enabled = enabled[i];
            }
            target = fsm.FsmVariables.FindFsmGameObject(FsmTargetBinding.VariableName);

            var expected = _expected == "local" ? HeroController.instance.gameObject
                : _expected == "remote" ? remote?.PlayerObject : null;
            if (target.Value != expected) return StepResult.Waiting($"target {target.Value?.name ?? "none"}, expected {expected?.name ?? "none"}; " +
                $"boss {fsm.transform.position}, local {HeroController.instance.transform.position}, " +
                $"remote {remote?.PlayerObject?.transform.position}, present {remote?.IsInLocalScene}, status {(remote == null ? CombatStatus.Unknown : combat.StatusOf(remote.Id))}");
            if (globalHero?.Value != before) return StepResult.Failed("global Hero changed");

            var bindings = fsm.Fsm.States.SelectMany(s => s.Actions).SelectMany(a => a.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Select(field => field.GetValue(a))).Count(value => ReferenceEquals(value, target)
                    || value is FsmOwnerDefault owner && ReferenceEquals(owner.GameObject, target));
            if (bindings == 0) return StepResult.Failed($"no action reads the private target; before entry {boundBefore}; " +
                $"scene {fsm.gameObject.scene.name}, active {fsm.gameObject.activeInHierarchy}; " +
                $"references {string.Join(", ", References(fsm).Select(value => value.Name).Distinct())}; " +
                $"variables {string.Join(", ", fsm.FsmVariables.GameObjectVariables.Select(value => value.Name))}");
            return StepResult.Succeeded($"target {target.Value?.name ?? "none"}, {bindings} private references, global Hero unchanged");
        }

        private static System.Collections.Generic.IEnumerable<FsmGameObject> References(PlayMakerFSM fsm)
        {
            foreach (var action in fsm.Fsm.States.SelectMany(state => state.Actions))
            {
                foreach (var field in action.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    var value = field.GetValue(action);
                    if (value is FsmGameObject variable) yield return variable;
                    if (value is FsmOwnerDefault owner && owner.GameObject != null) yield return owner.GameObject;
                }
            }
        }
    }
}
