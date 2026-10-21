using System;
using System.Collections.Generic;
using System.Linq;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sincroniza.Client.Barrier {
    /// <summary>
    /// Finds the start of each known fight in a loaded scene and holds it.
    /// </summary>
    public sealed class FightStarts {
        private readonly BossCatalog _catalog;
        private readonly ILog _log;
        private readonly List<HeldStart> _held = new List<HeldStart>();

        public FightStarts(BossCatalog catalog, ILog log) {
            _catalog = catalog;
            _log = log;
        }

        public IEnumerable<HeldStart> Held => _held;

        public IEnumerable<HeldStart> Of(string fightId) => _held.Where(h => h.FightId == fightId);

        /// <summary>Holds the starts that live in a scene that was just loaded.</summary>
        /// <param name="reached">Called with the fight id when the game tries to begin that fight.</param>
        public void InstallIn(Scene scene, Action<string> reached) {
            foreach (var fight in _catalog.InScene(scene.name)) {
                foreach (var start in fight.Starts) {
                    var fsm = FindFsm(scene, start.Object, start.Fsm);
                    if (fsm == null) {
                        continue;
                    }

                    var hold = FsmHold.Install(fsm, start.FromState, start.Event, () => reached(fight.Id));
                    if (hold == null) {
                        _log.Warn($"Fight {fight.Id}: {start.Object} / {start.Fsm} has no {start.Event} from {start.FromState}.");
                        continue;
                    }

                    _held.Add(new HeldStart(fight.Id, hold, fsm.gameObject));
                    _log.Info($"Fight {fight.Id}: holding {start.Event} from {start.FromState} on {start.Object}.");
                }
            }
        }

        /// <summary>The previous room's objects are gone.</summary>
        public void Clear() => _held.Clear();

        private static PlayMakerFSM FindFsm(Scene scene, string objectName, string fsmName) =>
            scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PlayMakerFSM>(true))
                .FirstOrDefault(fsm => fsm.gameObject.name == objectName && fsm.FsmName == fsmName);
    }

    /// <summary>
    /// A held start and the object whose area marks it.
    /// </summary>
    public sealed class HeldStart {
        // How far the knight must move from a start without its own area before it counts as away.
        private const float AwayDistance = 4f;

        private readonly GameObject _marker;

        public HeldStart(string fightId, FsmHold hold, GameObject marker) {
            FightId = fightId;
            Hold = hold;
            _marker = marker;
        }

        public string FightId { get; }
        public FsmHold Hold { get; }

        public bool IsAway(Vector2 knight) {
            if (_marker == null) {
                return true;
            }

            var area = _marker.GetComponent<Collider2D>();
            return area != null
                ? !area.OverlapPoint(knight)
                : Vector2.Distance(knight, _marker.transform.position) > AwayDistance;
        }
    }
}
