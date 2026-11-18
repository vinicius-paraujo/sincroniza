using System;
using Sincroniza.Client.Spectating;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>Dispatches the native dream-nail impact event, leaving the NPC's branching and actions enabled.</summary>
    public sealed class DreamNailBossStep : IStep
    {
        private readonly string _object;
        public DreamNailBossStep(string obj) { _object = obj; }
        public string Description => "deliver native DREAMNAIL impact to " + _object;
        public void Start() { }
        public StepResult Poll()
        {
            if (!Game.InGame) return StepResult.Waiting(Game.Describe());
            var fsm = BarrierProbe.Machine(_object, "Conversation Control");
            if (fsm == null) return StepResult.Waiting("waiting for dream warrior NPC");
            var before = fsm.ActiveStateName;
            if (before != "Idle" && !before.StartsWith("Sincroniza Wait ", StringComparison.Ordinal))
                return StepResult.Waiting("NPC is not ready for impact: " + before);
            FSMUtility.SendEventToGameObject(fsm.gameObject, "DREAMNAIL", false);
            return StepResult.Succeeded($"{before} -> {fsm.ActiveStateName}; native NPC branch retained");
        }
    }
    public sealed class ExpectFightActiveStep : IStep
    {
        private readonly string _fight;
        private readonly bool _active;
        private float _since = -1f;
        public ExpectFightActiveStep(string fight, bool active) { _fight = fight; _active = active; }
        public string Description => $"expect {_fight} authoritative active={_active} for one second";
        public void Start() { }
        public StepResult Poll()
        {
            var state = UnityEngine.Object.FindObjectOfType<SpectatorClient>()?.Fight;
            var active = state?.FightId == _fight && state.Active;
            if (active != _active) { _since = -1f; return StepResult.Waiting($"active={active}"); }
            if (_since < 0f) _since = Time.realtimeSinceStartup;
            return Time.realtimeSinceStartup - _since >= 1f ? StepResult.Succeeded($"active={active}") : StepResult.Waiting("sampling");
        }
    }
}
