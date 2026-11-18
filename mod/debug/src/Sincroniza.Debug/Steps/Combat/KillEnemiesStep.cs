using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Kills, with the game's own death, every active enemy whose name starts with the given prefix, for a while,
    /// so waves that come later are killed too. It logs each kill and, on each change, the state of an arena
    /// controller and whether a watched object is shown, to follow the fight through the waves.
    /// </summary>
    public sealed class KillEnemiesStep : IStep, IForcedStep
    {
        private readonly string _prefix;
        private readonly float _seconds;
        private readonly string _controller;
        private readonly string _watched;
        private float _since;
        private string _last;

        private readonly bool _onlyFighting;

        public KillEnemiesStep(string prefix, float seconds, string controller, string watched, bool onlyFighting = false)
        {
            _onlyFighting = onlyFighting;
            // "*" stands for every enemy of the room, whatever its name.
            _prefix = prefix == "*" ? "" : prefix;
            _seconds = seconds;
            _controller = controller;
            _watched = watched;
        }

        public string Description => $"kill every {_prefix} for {_seconds} s";

        public void Start() => _since = Time.unscaledTime;

        public StepResult Poll()
        {
            foreach (var enemy in Object.FindObjectsOfType<HealthManager>()
                         .Where(enemy => enemy.gameObject.activeInHierarchy && !enemy.isDead && enemy.hp > 0 && !enemy.IsInvincible && enemy.name.StartsWith(_prefix))
                         // Only enemies that have joined the fight: one still carried in by a summon, or buried with
                         // its body untouchable, is one the arena waits to see arrive, and killing it first stalls the waves.
                         .Where(enemy => !_onlyFighting || (!NailProbeStep.Carried(enemy.gameObject) && enemy.GetComponents<Collider2D>().Any(collider => collider.enabled && !collider.isTrigger))))
            {
                Modding.Logger.Log($"[Sincroniza Debug] Killing {enemy.name} at {(Vector2)enemy.transform.position}.");
                // A hit, not Die: a boss's own death, such as one that waits for an ally, only runs from a hit.
                enemy.Hit(new HitInstance
                {
                    Source = HeroController.instance.gameObject,
                    AttackType = AttackTypes.Nail,
                    DamageDealt = enemy.hp + 1,
                    Multiplier = 1f,
                    Direction = 0f,
                    MagnitudeMultiplier = 1f
                });
            }

            var state = Report();
            if (state != _last)
            {
                _last = state;
                Modding.Logger.Log($"[Sincroniza Debug] Arena: {state}.");
            }

            return Time.unscaledTime - _since < _seconds
                ? StepResult.Waiting(state)
                : StepResult.Succeeded(state);
        }

        private string Report()
        {
            var controller = GameObject.Find(_controller);
            var fsm = controller == null ? null : controller.GetComponents<PlayMakerFSM>().FirstOrDefault();
            var watched = Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(obj => obj.name == _watched && obj.scene.IsValid());
            return $"{_controller} {(controller == null ? "missing" : (controller.activeInHierarchy ? "on" : "off"))} in {(fsm == null ? "-" : fsm.ActiveStateName)}, "
                   + $"{_watched} {(watched == null ? "missing" : (watched.activeInHierarchy ? "shown" : "hidden"))}"
                   + $" in {(watched == null ? "-" : watched.GetComponents<PlayMakerFSM>().FirstOrDefault()?.ActiveStateName ?? "-")}"
                   + $", Cloth Fighter {(GameObject.Find("Cloth Fighter") != null ? "shown" : "absent")}";
        }
    }
}
