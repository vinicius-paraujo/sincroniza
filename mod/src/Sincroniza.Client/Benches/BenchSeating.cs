using System.Collections;
using System.Linq;
using HutongGames.PlayMaker;
using Modding;
using Sincroniza.Client.Barrier;
using Sincroniza.Core.Benches;
using Sincroniza.Core.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sincroniza.Client.Benches {
    // Gives each player on a bench a seat of their own. The bench's state machine is held at the moment it would
    // sit the knight; the seat comes from the server, and the knight walks there before the game seats it.
    public sealed class BenchSeating : MonoBehaviour {
        private const string BenchFsm = "Bench Control";
        private const string SitState = "Start Rest";
        private const string AdjustVariable = "Adjust Vector";

        private SeatRequester _seats;
        private ILog _log;
        private const float PlacementTolerance = 0.05f;
        private const float PlacementSeconds = 1f;

        private bool _seated;
        // A loaded scene checks twice whether the knight starts seated; only the first check takes a seat.
        private string _loadedSeatBench;
        private int _loadedSeat;

        public static void Attach(SeatRequester seats, ILog log) {
            var host = new GameObject("Sincroniza Bench Seating");
            DontDestroyOnLoad(host);
            var seating = host.AddComponent<BenchSeating>();
            seating._seats = seats;
            seating._log = log;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, _) => {
                seating._loadedSeatBench = null;
                seating.InstallIn(scene);
            };
            ModHooks.SetPlayerBoolHook += seating.BenchChanged;
        }

        // The game clears atBench when the knight gets up, which frees the seat.
        private bool BenchChanged(string name, bool value) {
            if (name == nameof(PlayerData.atBench) && !value && _seated) {
                _seated = false;
                _seats.Release();
            }

            return value;
        }

        private void InstallIn(Scene scene) {
            var benches = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PlayMakerFSM>(true))
                .Where(fsm => fsm.FsmName == BenchFsm && fsm.Fsm.GetState(SitState) != null);
            foreach (var fsm in benches) Install(fsm);
        }

        private void Install(PlayMakerFSM fsm) {
            var adjust = fsm.FsmVariables.FindFsmVector3(AdjustVariable);
            if (adjust == null) {
                _log.Warn($"Bench {fsm.gameObject.name} has no {AdjustVariable}; seats are not available there.");
                return;
            }

            var original = adjust.Value;
            FsmHold sit = null;
            sit = FsmHold.Install(fsm, "Can Rest?", "FINISHED", () => StartCoroutine(Sit(fsm, sit, adjust, original)));
            foreach (var check in new[] { "Check Start State", "Check Start State 2" }) {
                FsmHold load = null;
                load = FsmHold.Install(fsm, check, "START SITTING", () => StartCoroutine(Load(fsm, load, adjust, original)));
            }
        }

        // The player pressed up at the bench: walk to the free seat, then let the game seat the knight there.
        private IEnumerator Sit(PlayMakerFSM fsm, FsmHold hold, FsmVector3 adjust, Vector3 original) {
            var hero = HeroController.instance;
            var bench = fsm.transform.position.x;
            var side = hero.transform.position.x < bench ? -1 : 1;
            var seat = 0;
            yield return _seats.Request(Key(fsm), SeatCount(fsm), side, assigned => seat = assigned);

            var offset = BenchSeats.Offset(seat);
            if (seat != 0) yield return SeatWalk.To(hero, bench + offset);
            // The game moves the knight to the bench's centre plus this vector, so the seat is added to it.
            adjust.Value = original + new Vector3(offset, 0f, 0f);
            _seated = true;
            hold.Release();
        }

        // The save was loaded, or the session joined, with the knight already sitting: it appears in its own seat.
        private IEnumerator Load(PlayMakerFSM fsm, FsmHold hold, FsmVector3 adjust, Vector3 original) {
            if (_loadedSeatBench != Key(fsm)) {
                var seat = 0;
                yield return _seats.Request(Key(fsm), SeatCount(fsm), 1, assigned => seat = assigned);
                _loadedSeatBench = Key(fsm);
                _loadedSeat = seat;
            }

            // The game moves the seated knight by this vector, as when sitting down.
            var offset = BenchSeats.Offset(_loadedSeat);
            adjust.Value = original + new Vector3(offset, 0f, 0f);
            _seated = true;
            hold.Release();
            yield return Settle(fsm.transform.position.x + offset);
        }

        // One of the start routes seats the knight without that vector; the seat is then set directly.
        private static IEnumerator Settle(float targetX) {
            for (var waited = 0f; waited < PlacementSeconds; waited += Time.deltaTime) yield return null;
            var hero = HeroController.instance;
            if (hero == null || !PlayerData.instance.atBench) yield break;
            var position = hero.transform.position;
            if (Mathf.Abs(position.x - targetX) > PlacementTolerance) {
                hero.transform.position = new Vector3(targetX, position.y, position.z);
            }
        }

        private static int SeatCount(PlayMakerFSM fsm) => BenchSeats.Count(BenchGeometry.Width(fsm.gameObject));

        private static string Key(PlayMakerFSM fsm) => fsm.gameObject.scene.name + "/" + fsm.gameObject.name;
    }
}
