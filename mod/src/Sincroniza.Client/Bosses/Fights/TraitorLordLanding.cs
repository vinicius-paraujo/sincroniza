using System;
using System.Collections;
using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using MonoMod.RuntimeDetour;
using Sincroniza.Core.Logging;
using UnityEngine;

namespace Sincroniza.Client.Bosses.Fights
{
    /// <summary>
    /// After a change of scene host the Traitor Lord can rest slightly above the height its fall state waits for, and
    /// the fight stalls. Lowering it to that height lets the game's own comparison land it.
    /// </summary>
    public sealed class TraitorLordLanding
    {
        private const string Boss = "Mantis Traitor Lord";
        private const string FallState = "Fall";
        private const float RestSeconds = 1f;
        private const float RestSpeed = 0.01f;
        private const float BelowLanding = 0.01f;
        private const int HoldFrames = 5;
        private readonly ILog _log;
        private Hook _enterHook;

        public TraitorLordLanding(ILog log) { _log = log; }

        public void Register()
        {
            try
            {
                _enterHook = new Hook(typeof(FsmState).GetMethod(nameof(FsmState.OnEnter)),
                    (Action<Action<FsmState>, FsmState>)OnEnter);
            }
            catch (Exception e)
            {
                _log.Error($"Traitor Lord landing watch unavailable: {e}");
            }
        }

        private void OnEnter(Action<FsmState> original, FsmState state)
        {
            original(state);
            if (state.Name == FallState && state.Fsm.GameObject != null && state.Fsm.GameObject.name.StartsWith(Boss, StringComparison.Ordinal))
            {
                GameManager.instance.StartCoroutine(Watch(state));
            }
        }

        private IEnumerator Watch(FsmState state)
        {
            var boss = state.Fsm.GameObject;
            var body = boss.GetComponent<Rigidbody2D>();
            var landing = state.Actions.OfType<FloatCompare>().FirstOrDefault();
            var rest = 0f;
            while (boss != null && state.Fsm.ActiveState == state && landing != null)
            {
                rest = body != null && body.velocity.sqrMagnitude < RestSpeed ? rest + Time.deltaTime : 0f;
                if (rest >= RestSeconds)
                {
                    _log.Info($"Traitor Lord stalled at y {boss.transform.position.y}; lowering it to its landing height.");
                    var position = boss.transform.position;
                    position.y = landing.float2.Value - BelowLanding;
                    // The floor pushes a dynamic body back before the state compares its height, so hold it there.
                    var dynamicBody = body.isKinematic == false;
                    body.isKinematic = true;
                    boss.transform.position = position;
                    for (var frame = 0; frame < HoldFrames && boss != null && state.Fsm.ActiveState == state; frame++) yield return null;
                    if (body != null && dynamicBody) body.isKinematic = false;
                    yield break;
                }

                yield return null;
            }
        }
    }
}
