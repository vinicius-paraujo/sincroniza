using System.Collections.Generic;
using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using Modding;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Prepares a manual handover test: once this copy takes the room over from another player, it keeps the local
    /// knight from taking damage and shortens every wait of the room's enemies so they attack and shoot many times faster. Projectiles
    /// left over from a handover then pile up quickly enough to be seen.
    /// </summary>
    public sealed class HandoverStressStep : IStep
    {
        private static bool _installed, _wasGuest, _always;
        private static string _scene;
        private static float _enteredAt;
        private const float SettleSeconds = 3f;
        private static float _factor = 20f;
        private static readonly HashSet<FsmStateAction> Shortened = new HashSet<FsmStateAction>();

        /// <param name="always">Whether the scene host is protected and speeds enemies up from the start, not only after
        /// taking the room over.</param>
        public HandoverStressStep(float factor, bool always) { _factor = factor <= 0 ? 20f : factor; _always = always; }

        public string Description => $"keep the knight unhurt and speed enemies up {_factor}x after a handover";

        public void Start()
        {
            if (_installed) return;
            _installed = true;
            ModHooks.HeroUpdateHook += Update;
        }

        public StepResult Poll() => StepResult.Succeeded("installed");

        private static void Update()
        {
            // Only a copy that took the room over from someone else is protected and speeds its enemies up; before
            // the handover the fight runs as in normal play.
            // Being a guest elsewhere, such as in the town before the fight, says nothing about this room.
            if (Game.Scene != _scene)
            {
                _scene = Game.Scene;
                _enteredAt = UnityEngine.Time.unscaledTime;
                _wasGuest = false;
                PlayerData.instance.SetBool("isInvincible", false);
            }
            if (!StartReport.RunsRoom)
            {
                // Right after entering, nobody is scene host until HKMP decides, so only a guest that stays one
                // once the room has settled counts.
                if (UnityEngine.Time.unscaledTime - _enteredAt > SettleSeconds) _wasGuest = true;
                return;
            }
            if (!_wasGuest && !_always) return;
            PlayerData.instance.SetBool("isInvincible", true);
            foreach (var body in HandoverSnapshotStep.RunningBodies())
            {
                if (body.Value == null || !body.Value.activeInHierarchy) continue;
                foreach (var fsm in body.Value.GetComponents<PlayMakerFSM>())
                {
                    foreach (var action in fsm.FsmStates.SelectMany(state => state.Actions))
                    {
                        if (!Shortened.Add(action)) continue;
                        if (action is Wait wait) wait.time.Value /= _factor;
                        else if (action is WaitRandom random)
                        {
                            random.timeMin.Value /= _factor;
                            random.timeMax.Value /= _factor;
                        }
                    }
                }
            }
        }
    }
}
