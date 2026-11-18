using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    public sealed class RecoverShadeStep : IStep
    {
        private bool _hit;
        public string Description => "recover the active shade through native lethal damage";
        public void Start() { }
        public StepResult Poll()
        {
            if (_hit) return PlayerData.instance.geoPool == 0 ? StepResult.Succeeded("native shade released its Geo") : StepResult.Waiting("waiting for shade death");
            var shade = Object.FindObjectsOfType<HealthManager>().FirstOrDefault(enemy => enemy.name.Contains("Shade"));
            if (shade == null) return StepResult.Waiting("waiting for active shade; enemies: " + string.Join(", ", Object.FindObjectsOfType<HealthManager>().Select(enemy => enemy.name)));
            _hit = true;
            shade.ApplyExtraDamage(100000);
            return StepResult.Waiting($"shade {shade.name}: health {shade.hp}, dead {shade.isDead}");
        }
    }
}
