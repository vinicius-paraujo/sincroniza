using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Strikes an enemy once with the native nail and checks the damage of that first hit. The knight keeps
    /// swinging while it stands next to the enemy, so only the first change in health is the measured hit.
    /// </summary>
    public sealed class StrikeDamageStep : IStep, IForcedStep
    {
        private readonly string _enemy;
        private readonly int _expected;
        private readonly NailStrikeStep _strike;
        private int _before = -1;

        public StrikeDamageStep(string enemy, int expected)
        {
            _enemy = enemy;
            _expected = expected;
            _strike = new NailStrikeStep(enemy);
        }

        public string Description => $"strike {_enemy} once and expect {_expected} damage";

        public void Start() => _strike.Start();

        public StepResult Poll()
        {
            var enemy = EnemyObservation.Find(_enemy);
            if (enemy != null && _before < 0) _before = enemy.hp;
            if (enemy != null && _before >= 0 && enemy.hp != _before)
            {
                var damage = _before - enemy.hp;
                HeroController.instance.RelinquishControl();
                return damage == _expected
                    ? StepResult.Succeeded($"{_enemy}: {_before} to {enemy.hp}")
                    : StepResult.Failed($"{_enemy}: {_before} to {enemy.hp}, {damage} damage instead of {_expected}");
            }

            _strike.Poll();
            return StepResult.Waiting($"{_enemy} health {(enemy != null ? enemy.hp : -1)}");
        }
    }
}
