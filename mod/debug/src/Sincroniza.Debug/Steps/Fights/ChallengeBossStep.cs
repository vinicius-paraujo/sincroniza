using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>Exercises the challenge's native input guard without bypassing Can Talk?.</summary>
    public sealed class ChallengeBossStep : IStep, System.IDisposable
    {
        private readonly bool _reject;
        private float _sentAt;
        private bool _restoreControl;
        public ChallengeBossStep(bool reject) { _reject = reject; }
        public string Description => _reject ? "native challenge rejects unavailable input" : "confirm the native Mantis Lords challenge";
        public void Start() { }
        public void Dispose()
        {
            if (_restoreControl && HeroController.instance != null) HeroController.instance.RegainControl();
            _restoreControl = false;
        }
        public StepResult Poll()
        {
            if (!Game.InGame) return StepResult.Waiting(Game.Describe());
            var announced = Object.FindObjectOfType<Sincroniza.Client.Spectating.SpectatorClient>()?.Fight;
            // HKMP destroys the non-host prompt after accepting the challenge; its absence is expected after release.
            if (!_reject && _sentAt > 0f && announced?.FightId == "mantis-lords" && announced.Active)
                return StepResult.Succeeded("eligible challenge released; native prompt may already be removed by HKMP");
            var fsm = BarrierProbe.Machine("Challenge Prompt", "Challenge Start");
            var hero = HeroController.instance;
            if (fsm == null) return StepResult.Waiting("waiting for challenge prompt");
            if (_sentAt == 0f)
            {
                if (!hero.acceptingInput || (fsm.ActiveStateName != "In Range" && fsm.ActiveStateName != "In Range Turns"))
                    return StepResult.Waiting("waiting for native interaction range: " + fsm.ActiveStateName);
                if (_reject) { _restoreControl = true; hero.RelinquishControl(); }
                fsm.SendEvent("UP PRESSED");
                _sentAt = Time.unscaledTime;
                return StepResult.Waiting("allowing native eligibility checks to complete");
            }
            if (Time.unscaledTime - _sentAt < 0.15f) return StepResult.Waiting("sampling native guard");
            if (_restoreControl) { hero.RegainControl(); _restoreControl = false; }
            var waiting = BarrierProbe.Client.WaitingAt == "mantis-lords";
            var fight = Object.FindObjectOfType<Sincroniza.Client.Spectating.SpectatorClient>()?.Fight;
            var started = fight?.FightId == "mantis-lords" && fight.Active;
            if (_reject) return waiting || started ? StepResult.Failed("invalid input confirmed the barrier")
                : StepResult.Succeeded("native input rejection did not confirm the barrier: " + fsm.ActiveStateName);
            if (waiting || started) return StepResult.Succeeded("eligible native challenge reached the barrier: " + fsm.ActiveStateName);
            // Landing may finish after entering the prompt; retry the interaction, never force its eligibility state.
            _sentAt = 0f;
            return StepResult.Waiting("native challenge has not accepted input: " + fsm.ActiveStateName);
        }
    }
}
