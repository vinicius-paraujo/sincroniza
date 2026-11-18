using System.Linq;
using HutongGames.PlayMaker;
using Modding;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    // Drives the production hold and all original payment actions. Hidden menus are ticked explicitly so
    // their native waits and follow-up balance writes run without opening a dialogue on screen.
    public sealed class NativePaymentStep : IStep
    {
        private readonly string _kind;
        private readonly int _amount;
        private readonly string _expected;
        private PlayMakerFSM _machine;
        private GameObject _requester;
        private bool _enabled;
        private bool _entered;
        private float _started;
        private string _hold;
        private string _target;

        public NativePaymentStep(string kind, int amount, string expected) { _kind = kind; _amount = amount; _expected = expected; }
        public string Description => $"native {_kind} payment of {_amount}, expect {_expected}";

        public void Start() { }

        // The menus can be briefly unavailable right after another step used them, so the lookup waits instead of failing.
        private bool Find()
        {
            var bank = _kind == "deposit" || _kind == "withdraw";
            _machine = Object.FindObjectsOfType<PlayMakerFSM>(true).FirstOrDefault(fsm => bank
                ? fsm.FsmName == "Menu Control" && fsm.gameObject.name == (_kind == "deposit" ? "Deposit Menu" : "Withdraw Menu")
                : fsm.FsmName == "Dialogue Page Control" && fsm.gameObject.name == "Text YN");
            if (_machine == null) return false;
            Begin(bank);
            return true;
        }

        private void Begin(bool bank)
        {
            if (!_machine.Fsm.Preprocessed) _machine.Preprocess();
            _enabled = _machine.enabled;
            _machine.enabled = true;
            _machine.SetState("Init");
            _machine.SetState("Idle");
            _machine.FsmVariables.FindFsmInt(bank ? (_kind == "deposit" ? "Deposit Amount" : "Withdraw Amount") : "Toll Cost").Value = _amount;
            _requester = new GameObject("Debug Payment Requester");
            var requester = _machine.FsmVariables.FindFsmGameObject("Requester");
            if (requester != null) requester.Value = _requester;
            _target = _kind == "withdraw" ? "Add Geo" : "Take Geo";
            ModHooks.SetPlayerIntHook += ObserveDebit;
            _hold = bank ? "Sincroniza Wait Not Zero? FINISHED" : "Sincroniza Wait End Conversation YES";
            if (_machine.Fsm.GetState(_hold) == null) throw new ScenarioException($"Production payment hold not installed: {_hold}.");
            _started = Time.unscaledTime;
            _machine.SetState(_hold);
            if (_expected == "cancelled") _machine.SetState("Idle");
        }

        public StepResult Poll()
        {
            if (_machine == null && !Find()) return StepResult.Waiting($"native payment FSM for {_kind} not found yet");
            _entered |= _machine.ActiveStateName == _target;
            if (!_machine.gameObject.activeInHierarchy) _machine.Fsm.Update();
            var bank = _kind == "deposit" || _kind == "withdraw";
            var done = _machine.ActiveStateName == (bank ? "Menu 1 Up" : "Idle");
            if (!done || Time.unscaledTime - _started < 0.5f) return StepResult.Waiting($"state {_machine.ActiveStateName}");
            _machine.enabled = _enabled;
            ModHooks.SetPlayerIntHook -= ObserveDebit;
            Object.Destroy(_requester);
            var accepted = _entered;
            if (_expected != "either" && accepted != (_expected == "accepted"))
                return StepResult.Failed($"native {_kind} accepted {accepted}; Geo {PlayerData.instance.geo}, bank {PlayerData.instance.bankerBalance}");
            return StepResult.Succeeded($"accepted {accepted}; Geo {PlayerData.instance.geo}, bank {PlayerData.instance.bankerBalance}");
        }

        private int ObserveDebit(string field, int value)
        {
            if (field == "geo" && FsmExecutionStack.ExecutingFsm == _machine.Fsm
                && FsmExecutionStack.ExecutingStateName == _target) _entered = true;
            return value;
        }
    }
}
