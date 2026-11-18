using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Lists the enemies still alive in the room after a fight. Summons that outlive their boss would keep
    /// attacking players who already returned from the spectator mode.
    /// </summary>
    public sealed class ExpectNoEnemiesStep : IStep
    {
        // Enemies the room places on its own are not summons of the fight and may outlive it, as in the game.
        private static readonly System.Collections.Generic.HashSet<int> Placed = new System.Collections.Generic.HashSet<int>();
        private readonly float _seconds;
        private readonly bool _record;
        private float _started;
        public ExpectNoEnemiesStep(float seconds, bool record) { _seconds = seconds; _record = record; }
        public string Description => _record ? "record the enemies the room placed before the fight"
            : $"expect no living summoned enemy in the room within {_seconds:F0} s";
        public void Start() { }
        public StepResult Poll()
        {
            if (!Game.InGame) return StepResult.Waiting(Game.Describe());
            if (_started == 0f) _started = Time.unscaledTime;
            if (_record)
            {
                Placed.Clear();
                foreach (var enemy in Object.FindObjectsOfType<HealthManager>(true)) Placed.Add(enemy.GetInstanceID());
                return StepResult.Succeeded($"{Placed.Count} enemies placed by the room");
            }
            var alive = Object.FindObjectsOfType<HealthManager>().Where(enemy => !Placed.Contains(enemy.GetInstanceID()) && !enemy.isDead && enemy.hp > 0
                && enemy.gameObject.activeInHierarchy && enemy.gameObject.scene.name.StartsWith(Game.Scene)).Select(enemy => $"{enemy.name} {enemy.hp}").ToArray();
            if (alive.Length == 0) return StepResult.Succeeded("no living enemy");
            var text = string.Join(", ", alive);
            return Time.unscaledTime - _started < _seconds ? StepResult.Waiting(text) : StepResult.Failed($"still alive: {text}");
        }
    }
}
