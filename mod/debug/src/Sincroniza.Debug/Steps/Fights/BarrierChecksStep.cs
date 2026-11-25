using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Modding;
using Sincroniza.Client.Barrier;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    internal static class BarrierProbe
    {
        internal static BarrierClient Client => ReflectionHelper.GetField<BarrierInput, BarrierClient>(
            UnityEngine.Object.FindObjectOfType<BarrierInput>(), "_client");
        internal static PlayMakerFSM Machine(string obj, string fsm) => UnityEngine.Object.FindObjectsOfType<PlayMakerFSM>(true)
            .Where(machine => (machine.gameObject.name == obj || machine.gameObject.name == obj + "(Clone)") && machine.FsmName == fsm)
            .OrderByDescending(machine => machine.gameObject.activeInHierarchy).ThenByDescending(machine => machine.enabled).FirstOrDefault();
        internal static HealthManager Boss(string name) => UnityEngine.Object.FindObjectsOfType<HealthManager>(true)
            .Where(health => health.gameObject.name == name || health.gameObject.name == name + "(Clone)")
            .OrderByDescending(health => health.gameObject.activeInHierarchy).FirstOrDefault();

        // On a client the scene keeps its own boss frozen in the wait while HKMP's copy is the one that moves.
        internal static HealthManager LiveBoss(string name) => UnityEngine.Object.FindObjectsOfType<HealthManager>(true)
            .Where(health => health.gameObject.name == name || health.gameObject.name == name + "(Clone)")
            .OrderByDescending(health => health.gameObject.activeInHierarchy)
            .ThenByDescending(health => health.gameObject.name.EndsWith("(Clone)")).FirstOrDefault();
    }
    public sealed class HitBossStep : IStep
    {
        private const float Reach = 0.8f;
        private readonly string _boss;
        private readonly bool _held;
        private bool _placed;
        private bool _struck;
        private float _struckAt;
        private float _before;
        private readonly string _fsm, _readyState;
        public HitBossStep(string boss, bool held, string fsm, string readyState) { _boss = boss; _held = held; _fsm = fsm; _readyState = readyState; }
        public string Description => $"native nail attack on {_boss}{(_held ? " while waiting; health must be unchanged" : "")}";
        public void Start() { }
        public StepResult Poll()
        {
            if (!Game.InGame) return StepResult.Waiting(Game.Describe());
            HealthManager boss = _held ? BarrierProbe.Boss(_boss) : BarrierProbe.LiveBoss(_boss);
            if (boss == null || !boss.gameObject.activeInHierarchy) return StepResult.Waiting("waiting for active boss");
            HeroController hero = HeroController.instance;
            PlayMakerFSM control = BarrierProbe.Machine(_boss, _fsm);
            if (_struck)
            {
                // The last confirmation can be released before the next scenario frame; later steps assert the outcome.
                if (Time.unscaledTime - _struckAt < 0.4f) return StepResult.Waiting("allowing the native slash contact to run");
                if (_held && boss.hp != _before) return StepResult.Failed($"held health changed {_before} -> {boss.hp}");
                return StepResult.Succeeded($"native slash; health {_before} -> {boss.hp}; waiting {BarrierProbe.Client.WaitingAt}; "
                    + $"state {control?.ActiveStateName}; hero at {(Vector2)hero.transform.position}, grounded {hero.cState.onGround}");
            }
            if (!_held && !_placed)
            {
                // Placed beside the boss at its height, like a player jumping at a flying boss; waiting to land would
                // let a hovering boss pass above the slash.
                Bounds box = boss.GetComponent<Collider2D>().bounds;
                hero.transform.position = new Vector3(box.min.x - Reach, box.center.y, hero.transform.position.z);
                StandOnGround(hero);
                hero.FaceRight();
                _placed = true;
                return StepResult.Waiting("placed beside the boss");
            }
            if (!_held && _readyState != "*" && control != null && control.enabled && !_readyState.Split('|').Contains(control.ActiveStateName))
                return StepResult.Waiting($"native hit readiness: state {control.ActiveStateName}, expected {_readyState}");
            _before = boss.hp;
            _struck = true;
            _struckAt = Time.unscaledTime;
            // The same attack as the controller. While waiting it proves a real slash neither wakes nor damages.
            hero.Attack(GlobalEnums.AttackDirection.normal);
            return StepResult.Waiting("waiting for the native slash collider");
        }

        /// <summary>
        /// Lifts the knight onto the ground when its height beside a boss resting on the floor, such as a sleeping
        /// Gruz Mother, puts its feet inside the terrain. A knight beside a hovering boss is left in the air.
        /// </summary>
        private static void StandOnGround(HeroController hero)
        {
            const int Terrain = 1 << 8;
            Bounds knight = hero.GetComponent<Collider2D>().bounds;
            if (Physics2D.OverlapBox(knight.center, knight.size, 0f, Terrain) == null) return;
            RaycastHit2D ground = Physics2D.Raycast(new Vector2(knight.center.x, knight.max.y + 2f), Vector2.down, 4f + knight.size.y, Terrain);
            if (ground.collider == null) return;
            hero.transform.position += new Vector3(0f, ground.point.y + 0.05f - knight.min.y, 0f);
        }
    }
    public sealed class ExpectFightWaitStep : IStep
    {
        private readonly string _fight, _boss, _fsm, _kind, _folder;
        private float _since;
        private Vector3 _position;
        private bool _sampling;
        private int _samples;
        private readonly bool _moves;
        private readonly string _restState;
        private float _distance;
        public ExpectFightWaitStep(string folder, string fight, string boss, string fsm, string kind, bool moves, string restState = null)
        {
            _folder = folder; _fight = fight; _boss = boss; _fsm = fsm; _kind = kind;
            _moves = moves; _restState = restState;
        }
        public string Description => $"check {_fight} {_kind} for two seconds, including movement and hero control";
        public void Start() => Directory.CreateDirectory(_folder);
        public StepResult Poll()
        {
            if (!Game.InGame) return StepResult.Waiting(Game.Describe());
            HeroController hero = HeroController.instance;
            if (_kind == "free")
            {
                if (BarrierProbe.Client.WaitingAt != null || !hero.acceptingInput)
                {
                    _since = Time.unscaledTime;
                    return StepResult.Waiting("waiting for restored hero control");
                }
                if (_since == 0f) _since = Time.unscaledTime;
                return Time.unscaledTime - _since >= 2f ? StepResult.Succeeded("hero control restored for two seconds") : StepResult.Waiting("sampling control");
            }
            PlayMakerFSM machine = BarrierProbe.Machine(_boss, _fsm);
            if (machine == null || !machine.gameObject.activeInHierarchy)
            {
                IEnumerable<string> seen = UnityEngine.Object.FindObjectsOfType<PlayMakerFSM>(true).Where(f => f.FsmName == _fsm && f.gameObject.name.StartsWith(_boss))
                    .Select(f => $"{f.gameObject.name}@{f.gameObject.scene.name} self {f.gameObject.activeSelf} tree {f.gameObject.activeInHierarchy} parent {f.transform.parent?.name} state {f.ActiveStateName}");
                return StepResult.Waiting("waiting for active boss FSM; seen " + string.Join("; ", seen));
            }
            string waiting = BarrierProbe.Client.WaitingAt;
            string state = machine.ActiveStateName;
            // A body held upstream, at the arena controller, never leaves its own rest state.
            bool held = state?.StartsWith("Sincroniza Wait ", StringComparison.Ordinal) == true || (_restState != null && state == _restState);
            bool sceneHost = HkmpMenu.Find().ClientManager.IsSceneHost;
            Vector3 position = machine.transform.position;
            Vector2 velocity = machine.GetComponent<Rigidbody2D>()?.velocity ?? Vector2.zero;
            bool invincible = PlayerData.instance.GetBool("isInvincible");
            bool matches = _kind == "waiting" ? waiting == _fight && !hero.acceptingInput && invincible && (!sceneHost || held)
                // Behind Sincroniza's gates the waiting knight gets its movement back; the gates keep it inside.
                : _kind == "gated" ? waiting == _fight && invincible && (!sceneHost || held)
                // A cancelled start is rearmed to its native source state; stillness is what proves it did not wake.
                : _kind == "cancelled" ? waiting == null && hero.acceptingInput
                : waiting == null && !held && hero.acceptingInput;
            if (!matches)
            {
                if (_sampling) return StepResult.Failed($"lost {_kind}: wait {waiting}, state {state}, input {hero.acceptingInput}, invincible {invincible}");
                return StepResult.Waiting($"wait {waiting}, state {state}, input {hero.acceptingInput}, invincible {invincible}, host {sceneHost}");
            }
            if (!_sampling) { _sampling = true; _since = Time.unscaledTime; _position = position; }
            float distance = Vector2.Distance(position, _position);
            _distance = Mathf.Max(_distance, distance);
            string line = string.Format(CultureInfo.InvariantCulture, "{0:F3},{1},{2},{3},{4},{5},{6},{7:F4},{8:F4},{9:F4},{10:F4},{11:F4}",
                Time.unscaledTime, _fight, _kind, sceneHost, state, waiting, hero.acceptingInput, position.x, position.y, velocity.x, velocity.y, distance);
            File.AppendAllText(Path.Combine(_folder, "barrier.csv"), line + Environment.NewLine);
            _samples++;
            if (_kind != "running" && (distance > 0.15f || velocity.sqrMagnitude > 0.05f))
                return StepResult.Failed($"held boss moved: {distance:F3}, velocity {velocity}, state {state}");
            if (Time.unscaledTime - _since < 2f) return StepResult.Waiting($"{_samples} samples; state {state}");
            if (_moves && _distance < 0.2f) return StepResult.Waiting($"waiting for native movement; state {state}, max {_distance:F3}");
            return StepResult.Succeeded($"{_samples} samples, state {state}, max movement {_distance:F3}, input {hero.acceptingInput}, host {sceneHost}");
        }
    }
}

namespace Sincroniza.Debug.Steps
{
    /// <summary>Checks that the knight waits on the ground at the point shared by everyone waiting.</summary>
    public sealed class ExpectWaitPointStep : IStep
    {
        public string Description => "expect the knight settled inside the shared waiting area";
        public void Start() { }
        public StepResult Poll()
        {
            if (!Game.InGame) return StepResult.Waiting(Game.Describe());
            BarrierClient client = BarrierProbe.Client;
            Vector2? point = client.SharedPoint;
            if (client.WaitingAt == null || !point.HasValue) return StepResult.Waiting($"waiting {client.WaitingAt}, point {point}");
            var hero = (UnityEngine.Vector2)HeroController.instance.transform.position;
            float distance = UnityEngine.Vector2.Distance(hero, point.Value);
            // The point is the first knight's landing spot, so the floor must be right beneath it.
            RaycastHit2D floor = UnityEngine.Physics2D.Raycast(point.Value, UnityEngine.Vector2.down, 2.5f, 1 << 8);
            if (!new Sincroniza.Core.Barrier.WaitPoint(point.Value.x, point.Value.y).Contains(
                new Sincroniza.Core.Barrier.WaitPoint(hero.x, hero.y)))
                return StepResult.Waiting($"knight {hero} is {distance:F2} from point {point.Value}");
            return floor.collider != null
                ? StepResult.Succeeded($"at point {point.Value}, floor {floor.distance:F2} below")
                : StepResult.Failed($"point {point.Value} has no floor within 2.5 units");
        }
    }
}
