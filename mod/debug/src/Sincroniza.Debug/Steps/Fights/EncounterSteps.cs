using System.Linq;
using Modding;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Hero;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    internal static class EncounterObjects
    {
        internal static PlayMakerFSM Find(string name, string fsm) => Object.FindObjectsOfType<PlayMakerFSM>(true)
            .FirstOrDefault(machine => (machine.gameObject.scene.name == Game.Scene || machine.gameObject.scene.name == Game.Scene + "_boss") && machine.name == name && machine.FsmName == fsm);
    }

    public sealed class EnterEncounterStep : IStep, IForcedStep
    {
        private readonly string _name;
        private readonly string _fsm;
        private readonly float _offsetY;
        public EnterEncounterStep(string name, string fsm, float offsetY = 0f) { _name = name; _fsm = fsm; _offsetY = offsetY; }
        public string Description => $"enter the trigger of {_name} / {_fsm}";
        public void Start() { }
        public StepResult Poll()
        {
            var machine = EncounterObjects.Find(_name, _fsm);
            if (!Game.InGame || machine == null) return StepResult.Waiting("waiting for encounter trigger");
            var area = machine.GetComponent<Collider2D>();
            if (area == null) return StepResult.Failed("encounter has no trigger collider");
            var hero = HeroController.instance;
            PlayerData.instance.SetBool("isInvincible", true);
            hero.transform.position = area.bounds.center + new Vector3(0f, _offsetY, 0f);
            hero.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
            return StepResult.Succeeded($"trigger {area.bounds}, knight {hero.transform.position}, state {machine.ActiveStateName}");
        }
    }

    public sealed class ExpectEncounterStep : IStep
    {
        private readonly string _name;
        private readonly string _fsm;
        private readonly string _state;
        public ExpectEncounterStep(string name, string fsm, string state) { _name = name; _fsm = fsm; _state = state; }
        public string Description => $"expect {_name} / {_fsm} in {_state}";
        public void Start() { }
        public StepResult Poll()
        {
            var machine = EncounterObjects.Find(_name, _fsm);
            var current = machine?.ActiveStateName;
            // "not:A|B" waits for any state outside the list, for bosses whose fighting states pass too quickly to name one.
            var matches = _state == "waiting" ? current?.StartsWith("Sincroniza Wait ") == true
                : _state.StartsWith("not:") ? current != null && !_state.Substring(4).Split('|').Contains(current)
                : current == _state;
            return matches ? StepResult.Succeeded($"state {current}, input {HeroController.instance.acceptingInput}")
                : StepResult.Waiting($"state {current}");
        }
    }

    public sealed class ExpectBattleGatesStep : IStep
    {
        private readonly bool _closed;
        private readonly string[] _objects;
        public ExpectBattleGatesStep(bool closed, string[] objects) { _closed = closed; _objects = objects; }
        public string Description => $"expect battle gates {(_closed ? "closed" : "open")}";
        public void Start() { }
        public StepResult Poll()
        {
            // Named gates may live in the boss part of the room and be named with their scene, as the fights name them.
            var gates = Object.FindObjectsOfType<PlayMakerFSM>().Where(machine => machine.FsmName == "BG Control")
                .Where(machine => _objects.Length == 0
                    ? machine.gameObject.scene.name == Game.Scene
                    : (machine.gameObject.scene.name == Game.Scene || machine.gameObject.scene.name == Game.Scene + "_boss")
                        && Sincroniza.Core.Bosses.WaitArea.Names(_objects, machine.gameObject.scene.name, machine.gameObject.name))
                .Select(machine => machine.GetComponent<Collider2D>()).Where(collider => collider != null).ToArray();
            if (gates.Length == 0) return StepResult.Failed("no battle gate colliders found");
            var detail = string.Join(", ", gates.Select(gate => $"{gate.name}: {gate.enabled}, {gate.GetComponent<PlayMakerFSM>().ActiveStateName}, {gate.bounds}"))
                + $"; knight {HeroController.instance.transform.position}";
            return gates.All(gate => gate.enabled == _closed) ? StepResult.Succeeded(detail) : StepResult.Waiting(detail);
        }
    }

    public sealed class LeaveEncounterWaitStep : IStep
    {
        private float _start, _least, _most, _began;
        private string _early;
        public string Description => "leave the wait through the barrier's dash input";
        public void Start()
        {
            _start = _least = _most = HeroController.instance.transform.position.x;
            _began = Time.unscaledTime;
            ReflectionHelper.GetField<BarrierInput, BarrierClient>(Object.FindObjectOfType<BarrierInput>(), "_client").Tick(true);
        }
        // Behind gates the knight is first walked back without input; control returns when the walk ends.
        private static object Field(System.Type type, object owner, string name) =>
            type.GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance)?.GetValue(owner);

        public StepResult Poll()
        {
            var position = (Vector2)HeroController.instance.transform.position;
            _least = Mathf.Min(_least, position.x);
            _most = Mathf.Max(_most, position.x);
            var exit = GameObject.Find("right1");
            var detail = $"from x {_start:F1} to {position}, x range {_least:F1}..{_most:F1}, right1 at {(exit == null ? "none" : ((Vector2)exit.transform.position).ToString())}"
                + $", walk target {Field(typeof(HeroWalk), null, "_target") ?? "none"}"
                + ", solid gates " + Object.FindObjectsOfType<BoxCollider2D>().Count(c => c.name == "Sincroniza Wait Gate" && c.enabled)
                + $", locked {HeroLock.Locked}, input {HeroController.instance.acceptingInput}, control {!HeroController.instance.controlReqlinquished}";
            // The state one second in shows what drives or blocks the walk; by the end the walk has been undone.
            if (_early == null && Time.unscaledTime - _began > 1f) _early = detail;
            return !HeroLock.Locked && HeroController.instance.acceptingInput ? StepResult.Succeeded("control back; " + detail + "; one second in: " + (_early ?? "-")) : StepResult.Waiting("walking back; " + detail);
        }
    }

    public sealed class DefeatEncounterStep : IStep
    {
        private readonly string _name;
        private readonly string _fsm;
        private readonly string _end;
        private float _last;
        private int _defeated;
        private readonly bool _everyEnemy;
        // Some arenas bring their boss in without linking it to the battle scene, so only the room can name it.
        public DefeatEncounterStep(string name, string fsm, string end, bool everyEnemy = false) { _name = name; _fsm = fsm; _end = end; _everyEnemy = everyEnemy; }
        public string Description => $"defeat native waves of {_name} until {_end}";
        public void Start() { }
        public StepResult Poll()
        {
            var machine = EncounterObjects.Find(_name, _fsm);
            if (machine == null)
            {
                var seen = Object.FindObjectsOfType<PlayMakerFSM>(true).Where(candidate => candidate.name == _name)
                    .Select(candidate => $"{candidate.FsmName}@{candidate.gameObject.scene.name}");
                return StepResult.Waiting($"waiting for encounter in {Game.Scene}; seen {string.Join(", ", seen)}");
            }
            if (machine.ActiveStateName == _end) return StepResult.Succeeded($"{_defeated} enemies defeated; state {_end}");
            if (Time.unscaledTime - _last > 0.5f)
            {
                _last = Time.unscaledTime;
                var enemies = Object.FindObjectsOfType<HealthManager>().Where(enemy => !enemy.isDead
                    && (_everyEnemy || ReflectionHelper.GetField<HealthManager, GameObject>(enemy, "battleScene") == machine.gameObject)).ToArray();
                foreach (var enemy in enemies)
                {
                    enemy.ApplyExtraDamage(100000);
                    // Extra damage ignores a body that only answers to hits.
                    if (!enemy.isDead) enemy.Hit(new HitInstance
                    {
                        Source = HeroController.instance.gameObject,
                        AttackType = AttackTypes.Nail,
                        DamageDealt = 100,
                        Multiplier = 1f,
                        MagnitudeMultiplier = 1f,
                        IgnoreInvulnerable = true
                    });
                    _defeated++;
                }
            }
            return StepResult.Waiting($"{_defeated} enemies defeated; state {machine.ActiveStateName}; alive: " +
                string.Join(", ", Object.FindObjectsOfType<HealthManager>().Where(enemy => !enemy.isDead).Select(enemy => $"{enemy.gameObject.name} hp {enemy.hp} state {enemy.GetComponent<PlayMakerFSM>()?.ActiveStateName}").ToArray()));
        }
    }
}
