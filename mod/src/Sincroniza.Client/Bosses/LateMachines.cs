using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Sincroniza.Client.Bosses
{
    /// <summary>
    /// Keeps some state machines of a boss running after its others, as in the game. Unity updates the components
    /// of an object in an order that changes when one is switched off and on, which HKMP does with an enemy's
    /// machines as the room passes between players. Nosk's climb then runs before its charge, the charge's push
    /// undoes the climb every frame, and Nosk runs against a step for good. Switching the late machine off and on
    /// again, once the others have come back, puts it last again.
    /// </summary>
    public sealed class LateMachines : MonoBehaviour
    {
        private BossCatalog _catalog;
        private ILog _log;
        // The other machines each late machine was last put behind; it moves again once any of them comes back on.
        private readonly Dictionary<PlayMakerFSM, HashSet<PlayMakerFSM>> _behind = new Dictionary<PlayMakerFSM, HashSet<PlayMakerFSM>>();

        public static void Attach(BossCatalog catalog, ILog log)
        {
            var host = new GameObject("Sincroniza Late Machines");
            DontDestroyOnLoad(host);
            var late = host.AddComponent<LateMachines>();
            late._catalog = catalog; late._log = log;
        }

        private void Update()
        {
            var scene = UnitySceneManager.GetActiveScene().name;
            var wanted = _catalog.InScene(scene).SelectMany(fight => fight.LateMachines).ToList();
            if (wanted.Count == 0) { _behind.Clear(); return; }
            foreach (var late in wanted)
            {
                foreach (var machine in FindObjectsOfType<PlayMakerFSM>().Where(fsm => fsm.FsmName == late.Fsm && fsm.gameObject.name == late.Object))
                {
                    var others = new HashSet<PlayMakerFSM>(machine.GetComponents<PlayMakerFSM>().Where(fsm => fsm != machine && fsm.enabled));
                    if (_behind.TryGetValue(machine, out var before) && others.IsSubsetOf(before)) continue;
                    // Restarted, the machine begins again; it is moved only while it rests, never in the middle of its work.
                    if (!Resting(machine)) continue;
                    machine.enabled = false;
                    machine.enabled = true;
                    _behind[machine] = others;
                    _log.Info($"{late.Object}: {late.Fsm} runs after its other machines again.");
                }
            }
        }

        // At its first state, or where that state leads by itself.
        private static bool Resting(PlayMakerFSM machine)
        {
            var start = machine.Fsm.StartState;
            if (machine.ActiveStateName == start) return true;
            var first = machine.Fsm.GetState(start);
            return first != null && first.Transitions.Any(transition => transition.EventName == "FINISHED" && transition.ToState == machine.ActiveStateName);
        }
    }
}
