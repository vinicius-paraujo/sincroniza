using System.Collections;
using System.Linq;
using HutongGames.PlayMaker;
using Modding;
using Sincroniza.Client.StateMachines;
using Sincroniza.Core.Benches;
using Sincroniza.Core.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sincroniza.Client.Benches
{
    // Gives each player on a bench a seat of their own. The bench's state machine is held at the moment it would
    // sit the knight; the seat comes from the server, and the knight walks there before the game seats it.
    public sealed class BenchSeating : MonoBehaviour
    {
        private const string BenchFsm = "Bench Control";
        private const string SitState = "Start Rest";
        private const string AdjustVariable = "Adjust Vector";

        private SeatRequester _seats;
        private ILog _log;
        private bool _seated;

        public static void Attach(SeatRequester seats, ILog log)
        {
            var host = new GameObject("Sincroniza Bench Seating");
            DontDestroyOnLoad(host);
            var seating = host.AddComponent<BenchSeating>();
            seating._seats = seats;
            seating._log = log;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, _) =>
            {
                seating._seated = false;
                seating.InstallIn(scene);
            };
            ModHooks.SetPlayerBoolHook += seating.BenchChanged;
        }

        // The game clears atBench when the knight gets up, which frees the seat.
        private bool BenchChanged(string name, bool value)
        {
            if (name == nameof(PlayerData.atBench) && !value && _seated)
            {
                _seated = false;
                _seats.Release();
            }

            return value;
        }

        private void InstallIn(Scene scene)
        {
            var benches = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<PlayMakerFSM>(true))
                .Where(fsm => fsm.FsmName == BenchFsm && fsm.Fsm.GetState(SitState) != null);
            foreach (var fsm in benches) Install(fsm);
        }

        private void Install(PlayMakerFSM fsm)
        {
            var adjust = fsm.FsmVariables.FindFsmVector3(AdjustVariable);
            if (adjust == null)
            {
                _log.Warn($"Bench {fsm.gameObject.name} has no {AdjustVariable}; seats are not available there.");
                return;
            }

            var original = adjust.Value;
            FsmHold sit = null;
            sit = FsmHold.Install(fsm, "Can Rest?", "FINISHED", () => StartCoroutine(Sit(fsm, sit, adjust, original)));
            // Both loaded-seat routes converge here after the game's own translation of the knight.
            FsmHold load = null;
            load = FsmHold.Install(fsm, "Kinemetise", "FINISHED", () => StartCoroutine(Load(fsm, load, adjust, original)));
        }

        // The player pressed up at the bench: walk to the free seat, then let the game seat the knight there.
        private IEnumerator Sit(PlayMakerFSM fsm, FsmHold hold, FsmVector3 adjust, Vector3 original)
        {
            var hero = HeroController.instance;
            var bench = fsm.transform.position.x;
            var side = hero.transform.position.x < bench ? -1 : 1;
            var seat = 0;
            yield return _seats.Request(Key(fsm), SeatCount(fsm), side, assigned => seat = assigned);
            if (fsm == null || !hold.IsHeld) yield break;

            var offset = BenchSeats.Offset(seat);
            if (seat != 0) yield return SeatWalk.To(hero, bench + original.x + offset);
            if (fsm == null || !hold.IsHeld) yield break;
            // The game moves the knight to the bench's centre plus this vector, so the seat is added to it.
            adjust.Value = original + new Vector3(offset, 0f, 0f);
            _seated = true;
            hold.Release();
        }

        // The save was loaded, or the session joined, with the knight already sitting: it appears in its own seat.
        private IEnumerator Load(PlayMakerFSM fsm, FsmHold hold, FsmVector3 adjust, Vector3 original)
        {
            var seat = 0;
            yield return _seats.Request(Key(fsm), SeatCount(fsm), 1, assigned => seat = assigned);
            if (fsm == null || !hold.IsHeld) yield break;
            var hero = HeroController.instance;
            var offset = BenchSeats.Offset(seat);
            // Set the final X after native placement so the saved offset is never added a second time.
            var position = hero.transform.position;
            hero.transform.position = new Vector3(fsm.transform.position.x + original.x + offset, position.y, position.z);
            adjust.Value = original + new Vector3(offset, 0f, 0f);
            _seated = true;
            hold.Release();
        }

        private static int SeatCount(PlayMakerFSM fsm) => BenchSeats.Count(BenchGeometry.Width(fsm.gameObject));

        private static string Key(PlayMakerFSM fsm) => fsm.gameObject.scene.name + "/" + fsm.gameObject.name;
    }
}
