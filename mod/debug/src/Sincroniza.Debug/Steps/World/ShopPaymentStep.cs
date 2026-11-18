using System.Linq;
using HutongGames.PlayMaker;
using Modding;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    // Exercises the native stock flag and debit together. The later shop-window animations are outside
    // this fixture: its FINISHED transition returns to Listen after both original purchase actions run.
    public sealed class ShopPaymentStep : IStep
    {
        private readonly int _amount;
        private readonly string _stock;
        private readonly bool _accepted;
        private PlayMakerFSM _machine;
        private FsmTransition _exit;
        private string _originalExit;
        private FsmState _originalState;
        private bool _debited;
        private float _started;

        public ShopPaymentStep(int amount, string stock, bool accepted) { _amount = amount; _stock = stock; _accepted = accepted; }
        public string Description => $"native shop payment {_amount}, stock {_stock}, accepted {_accepted}";

        public void Start()
        {
            _machine = Object.FindObjectsOfType<PlayMakerFSM>(true).First(fsm => fsm.FsmName == "Confirm Control" && fsm.gameObject.name == "UI List");
            if (!_machine.Fsm.Preprocessed) _machine.Preprocess();
            _machine.enabled = true;
            _machine.SetState("Init");
            _machine.SetState("Listen");
            _machine.FsmVariables.FindFsmInt("Cost").Value = _amount;
            _machine.FsmVariables.FindFsmString("PD Bool Name").Value = _stock;
            _exit = _machine.Fsm.GetState("Deduct Geo and set PD").Transitions.Single(t => t.EventName == "FINISHED");
            _originalExit = _exit.ToState;
            _originalState = _exit.ToFsmState;
            _exit.ToState = "Listen";
            _exit.ToFsmState = _machine.Fsm.GetState("Listen");
            ModHooks.SetPlayerIntHook += ObserveDebit;
            _started = Time.unscaledTime;
            _machine.SetState("Sincroniza Wait Trinket? NO");
        }

        public StepResult Poll()
        {
            if (!_machine.gameObject.activeInHierarchy) _machine.Fsm.Update();
            var state = _machine.ActiveStateName;
            if (state != "Listen" && state != "Reset" || Time.unscaledTime - _started < 0.5f)
                return StepResult.Waiting($"state {state}");
            _exit.ToState = _originalExit;
            _exit.ToFsmState = _originalState;
            ModHooks.SetPlayerIntHook -= ObserveDebit;
            var owned = PlayerData.instance.GetBool(_stock);
            return _debited == _accepted && owned == _accepted
                ? StepResult.Succeeded($"native debit {_debited}, stock {owned}, Geo {PlayerData.instance.geo}")
                : StepResult.Failed($"native debit {_debited}, stock {owned}, Geo {PlayerData.instance.geo}");
        }

        private int ObserveDebit(string name, int value)
        {
            if (name == "geo" && FsmExecutionStack.ExecutingFsm == _machine.Fsm
                && FsmExecutionStack.ExecutingStateName == "Deduct Geo and set PD") _debited = true;
            return value;
        }
    }
}
