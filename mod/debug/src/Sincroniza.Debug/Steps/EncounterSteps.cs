using System.Linq;
using Modding;
using Sincroniza.Client.Barrier;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps {
    internal static class EncounterObjects {
        internal static PlayMakerFSM Find(string name, string fsm) => Object.FindObjectsOfType<PlayMakerFSM>(true)
            .FirstOrDefault(machine => (machine.gameObject.scene.name == Game.Scene || machine.gameObject.scene.name == Game.Scene + "_boss") && machine.name == name && machine.FsmName == fsm);
    }

    public sealed class EnterEncounterStep : IStep, IForcedStep {
        private readonly string _name;
        private readonly string _fsm;
        private readonly float _offsetY;
        public EnterEncounterStep(string name, string fsm, float offsetY = 0f) { _name = name; _fsm = fsm; _offsetY = offsetY; }
        public string Description => $"enter the trigger of {_name} / {_fsm}";
        public void Start() { }
        public StepResult Poll() {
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

    public sealed class ExpectEncounterStep : IStep {
        private readonly string _name;
        private readonly string _fsm;
        private readonly string _state;
        public ExpectEncounterStep(string name, string fsm, string state) { _name = name; _fsm = fsm; _state = state; }
        public string Description => $"expect {_name} / {_fsm} in {_state}";
        public void Start() { }
        public StepResult Poll() {
            var machine = EncounterObjects.Find(_name, _fsm);
            var current = machine?.ActiveStateName;
            var matches = _state == "waiting" ? current?.StartsWith("Sincroniza Wait ") == true : current == _state;
            return matches ? StepResult.Succeeded($"state {current}, input {HeroController.instance.acceptingInput}")
                : StepResult.Waiting($"state {current}");
        }
    }

    public sealed class ExpectBattleGatesStep : IStep {
        private readonly bool _closed;
        private readonly string[] _objects;
        public ExpectBattleGatesStep(bool closed, string[] objects) { _closed = closed; _objects = objects; }
        public string Description => $"expect battle gates {(_closed ? "closed" : "open")}";
        public void Start() { }
        public StepResult Poll() {
            var gates = Object.FindObjectsOfType<PlayMakerFSM>().Where(machine => machine.gameObject.scene.name == Game.Scene && machine.FsmName == "BG Control")
                .Where(machine => _objects.Length == 0 || _objects.Contains(machine.gameObject.name))
                .Select(machine => machine.GetComponent<Collider2D>()).Where(collider => collider != null).ToArray();
            if (gates.Length == 0) return StepResult.Failed("no battle gate colliders found");
            var detail = string.Join(", ", gates.Select(gate => $"{gate.name}: {gate.enabled}, {gate.GetComponent<PlayMakerFSM>().ActiveStateName}"));
            return gates.All(gate => gate.enabled == _closed) ? StepResult.Succeeded(detail) : StepResult.Waiting(detail);
        }
    }

    public sealed class LeaveEncounterWaitStep : IStep {
        public string Description => "leave the wait through the barrier's dash input";
        public void Start() => ReflectionHelper.GetField<BarrierInput, BarrierClient>(Object.FindObjectOfType<BarrierInput>(), "_client").Tick(true);
        public StepResult Poll() => HeroController.instance.acceptingInput ? StepResult.Succeeded() : StepResult.Failed("input was not restored");
    }

    public sealed class DefeatEncounterStep : IStep {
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
        public StepResult Poll() {
            var machine = EncounterObjects.Find(_name, _fsm);
            if (machine == null) {
                var seen = Object.FindObjectsOfType<PlayMakerFSM>(true).Where(candidate => candidate.name == _name)
                    .Select(candidate => $"{candidate.FsmName}@{candidate.gameObject.scene.name}");
                return StepResult.Waiting($"waiting for encounter in {Game.Scene}; seen {string.Join(", ", seen)}");
            }
            if (machine.ActiveStateName == _end) return StepResult.Succeeded($"{_defeated} enemies defeated; state {_end}");
            if (Time.unscaledTime - _last > 0.5f) {
                _last = Time.unscaledTime;
                var enemies = Object.FindObjectsOfType<HealthManager>().Where(enemy => !enemy.isDead
                    && (_everyEnemy || ReflectionHelper.GetField<HealthManager, GameObject>(enemy, "battleScene") == machine.gameObject)).ToArray();
                foreach (var enemy in enemies) {
                    enemy.ApplyExtraDamage(100000);
                    // Extra damage ignores a body that only answers to hits.
                    if (!enemy.isDead) enemy.Hit(new HitInstance { Source = HeroController.instance.gameObject, AttackType = AttackTypes.Nail,
                        DamageDealt = 100, Multiplier = 1f, MagnitudeMultiplier = 1f, IgnoreInvulnerable = true });
                    _defeated++;
                }
            }
            return StepResult.Waiting($"{_defeated} enemies defeated; state {machine.ActiveStateName}; alive: " +
                string.Join(", ", Object.FindObjectsOfType<HealthManager>().Where(enemy => !enemy.isDead).Select(enemy => $"{enemy.gameObject.name} hp {enemy.hp} state {enemy.GetComponent<PlayMakerFSM>()?.ActiveStateName}").ToArray()));
        }
    }
}
