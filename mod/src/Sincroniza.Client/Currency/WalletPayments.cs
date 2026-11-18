using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using MonoMod.RuntimeDetour;
using Sincroniza.Client.StateMachines;
using Sincroniza.Core.Currency;
using Sincroniza.Core.Logging;
using UnityEngine;

namespace Sincroniza.Client.Currency
{
    // The game grants purchases before or after its debit depending on the menu. Holding the incoming
    // transition keeps those native effects together and prevents two purchases spending the same last Geo.
    public sealed class WalletPayments
    {
        private readonly WalletClient _wallet;
        private readonly ILog _log;
        private readonly HashSet<PlayMakerFSM> _installed = new HashSet<PlayMakerFSM>();
        private readonly HashSet<PlayMakerFSM> _failed = new HashSet<PlayMakerFSM>();
        private readonly Dictionary<FsmState, HashSet<string>> _paid = new Dictionary<FsmState, HashSet<string>>();
        private readonly Dictionary<FsmState, int> _shadeShares = new Dictionary<FsmState, int>();
        private readonly HashSet<FsmState> _completeOnWrite = new HashSet<FsmState>();
        private Hook _enterHook;
        private bool _deathPending;

        public WalletPayments(WalletClient wallet, ILog log) { _wallet = wallet; _log = log; }

        public void Register()
        {
            try
            {
                _enterHook = new Hook(typeof(FsmState).GetMethod(nameof(FsmState.OnEnter)),
                    (Action<Action<FsmState>, FsmState>)OnEnter);
            }
            catch (Exception error)
            {
                _log.Error($"Could not install payment holds: {error}");
                return;
            }
            _wallet.NativeWrite = NativeWrite;
            On.GameManager.PlayerDead += PlayerDead;
            On.GeoCounter.ToZero += (original, counter) =>
            {
                if (_wallet.Connected) counter.NewSceneRefresh(); else original(counter);
            };
            UnityEngine.SceneManagement.SceneManager.sceneUnloaded += scene =>
            {
                _installed.RemoveWhere(fsm => fsm == null || fsm.gameObject.scene == scene);
                _failed.RemoveWhere(fsm => fsm == null || fsm.gameObject.scene == scene);
                foreach (var state in _paid.Keys.Where(state => state.Fsm.Owner == null || state.Fsm.GameObject.scene == scene).ToArray()) _paid.Remove(state);
                foreach (var state in _shadeShares.Keys.Where(state => state.Fsm.Owner == null || state.Fsm.GameObject.scene == scene).ToArray()) _shadeShares.Remove(state);
                _completeOnWrite.RemoveWhere(state => state.Fsm.Owner == null || state.Fsm.GameObject.scene == scene);
            };
        }

        private void OnEnter(Action<FsmState> original, FsmState state)
        {
            if (state.Fsm.Owner is PlayMakerFSM fsm)
            {
                try
                {
                    CancelUncharged(state);
                    Prepare(fsm);
                }
                catch (Exception error)
                {
                    if (_failed.Add(fsm)) _log.Error($"Payment setup failed on {fsm.name}/{fsm.FsmName}; native state still runs: {error}");
                }
            }
            original(state);
        }

        // A released purchase is completed by the game's own Geo write in its target state. When the machine moves
        // on without that write, the reservation would block every later purchase, so it returns to the wallet.
        private void CancelUncharged(FsmState entered)
        {
            var uncharged = _completeOnWrite.FirstOrDefault(target => target.Fsm == entered.Fsm && target != entered);
            if (uncharged == null) return;
            _completeOnWrite.Remove(uncharged);
            _paid.Remove(uncharged);
            _wallet.Request(WalletOperation.CancelPayment, 0);
            _log.Warn($"Payment released at {uncharged.Fsm.Name}/{uncharged.Name} without a Geo write; reservation returned.");
        }

        private void Prepare(PlayMakerFSM fsm)
        {
            if (_installed.Contains(fsm) || _failed.Contains(fsm)) return;
            if (fsm.FsmName != "Dialogue Page Control" && fsm.FsmName != "Confirm Control"
                && fsm.FsmName != "Hero Death Anim" && fsm.FsmName != "Menu Control"
                && (fsm.FsmName != "Conversation Control" || fsm.gameObject.name != "Fountain Donation")) return;
            // Sleeping menus have not resolved their serialized action variables yet.
            if (!fsm.Fsm.Preprocessed) fsm.Preprocess();
            switch (fsm.FsmName)
            {
                case "Dialogue Page Control":
                    Install(fsm, "Take Geo", "Toll Cost", WalletOperation.Spend, "No");
                    break;
                case "Confirm Control":
                    Install(fsm, "Deduct Geo and set PD", "Cost", WalletOperation.Spend, "Reset");
                    break;
                case "Hero Death Anim":
                    Install(fsm, "Remove Geo", null, WalletOperation.Death, null);
                    break;
                case "Menu Control":
                    if (fsm.gameObject.name == "Deposit Menu") Install(fsm, "Take Geo", "Deposit Amount", WalletOperation.Deposit, "Menu Down", "Increment Balance");
                    else if (fsm.gameObject.name == "Withdraw Menu") Install(fsm, "Add Geo", "Withdraw Amount", WalletOperation.Withdraw, "Menu Down", "Decrement Balance");
                    break;
                case "Conversation Control":
                    if (fsm.gameObject.name != "Fountain Donation") return;
                    Install(fsm, "Partial Donate", "Geo on Hand", WalletOperation.Spend, "Talk Finish");
                    Install(fsm, "Full Donation", "Amount to Donate", WalletOperation.Spend, "Talk Finish");
                    break;
                default: return;
            }
            _installed.Add(fsm);
        }

        private void Install(PlayMakerFSM fsm, string target, string amount, WalletOperation operation, string declined, string bankState = null)
        {
            var destination = fsm.Fsm.GetState(target);
            if (destination == null) return;
            foreach (var state in fsm.Fsm.States.ToArray())
            {
                foreach (var transition in state.Transitions.Where(t => t.ToState == target).ToArray())
                {
                    FsmHold hold = null;
                    hold = FsmHold.Install(fsm, state.Name, transition.EventName,
                        () => Pay(fsm, hold, destination, amount, operation, declined, bankState));
                }
            }
        }

        private void Pay(PlayMakerFSM fsm, FsmHold hold, FsmState target, string amountName,
            WalletOperation operation, string declined, string bankState)
        {
            // A payment made while a drop may still resume waits for the reconnection like any other.
            if (!_wallet.Connected && !_wallet.Resuming) { hold.Release(); return; }
            var amount = amountName == null ? 0 : fsm.FsmVariables.FindFsmInt(amountName)?.Value
                ?? throw new InvalidOperationException($"Missing payment amount {amountName}.");
            if (operation != WalletOperation.Death && amount <= 0) { hold.Release(); return; }
            if (operation == WalletOperation.Death) _deathPending = true;
            _wallet.Request(operation, amount, (reply, share) =>
            {
                _deathPending = false;
                var accepted = reply == WalletReply.Accepted;
                if (fsm == null || !hold.IsHeld)
                {
                    if (accepted && operation != WalletOperation.Death && _wallet.Connected) _wallet.Request(WalletOperation.CancelPayment, 0);
                    return;
                }
                // After disconnection the original death or purchase must still finish locally.
                if (reply == WalletReply.Unavailable || !_wallet.Connected) { hold.Release(); return; }
                if (!accepted)
                {
                    _log.Info($"Payment declined: {fsm.name}/{target.Name}, {amount} Geo.");
                    if (declined != null) fsm.SetState(declined);
                    return;
                }
                AllowPaidWrite(target, nameof(PlayerData.geo));
                if (operation != WalletOperation.Death) _completeOnWrite.Add(target);
                if (operation == WalletOperation.Death)
                {
                    _shadeShares[target] = share;
                    AllowPaidWrite(target, nameof(PlayerData.geoPool));
                }
                if (bankState != null) AllowPaidWrite(fsm.Fsm.GetState(bankState), nameof(PlayerData.bankerBalance));
                hold.Release();
            });
        }

        private void AllowPaidWrite(FsmState state, string field)
        {
            if (!_paid.TryGetValue(state, out var fields)) { fields = new HashSet<string>(); _paid[state] = fields; }
            fields.Add(field);
        }

        private bool NativeWrite(string name, int value)
        {
            var state = FsmExecutionStack.ExecutingState;
            if (state == null || !_paid.TryGetValue(state, out var fields) || !fields.Remove(name)) return false;
            if (name == nameof(PlayerData.geoPool) && _shadeShares.TryGetValue(state, out var share))
            {
                PlayerData.instance.geoPool = share;
                _shadeShares.Remove(state);
            }
            if (fields.Count == 0) _paid.Remove(state);
            if (name == nameof(PlayerData.geo) && _completeOnWrite.Remove(state)) _wallet.Request(WalletOperation.CompletePayment, 0);
            _log.Debug($"Native payment write already applied: {state.Fsm.Name}/{state.Name}, {name}.");
            return true;
        }

        private IEnumerator PlayerDead(On.GameManager.orig_PlayerDead original, GameManager game, float waitTime)
        {
            // The death animation starts before PlayerDead. Its shade transfer must finish before either native save.
            while (_deathPending) yield return null;
            yield return null;
            yield return original(game, waitTime);
        }
    }
}
