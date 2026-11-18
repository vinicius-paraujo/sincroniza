using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    public sealed class DefeatBossStep : IStep
    {
        private readonly string _boss;
        public DefeatBossStep(string boss) { _boss = boss; }
        public string Description => $"apply lethal native extra damage to {_boss}";
        public void Start() { }

        public StepResult Poll()
        {
            var boss = Object.FindObjectsOfType<HealthManager>(true)
                .Where(enemy => enemy.gameObject.name == _boss || enemy.gameObject.name == _boss + "(Clone)")
                .OrderByDescending(enemy => enemy.gameObject.name == _boss).FirstOrDefault();
            if (boss == null) return StepResult.Waiting("waiting for boss health manager; available: " + string.Join(", ",
                Object.FindObjectsOfType<HealthManager>(true).Select(enemy => enemy.gameObject.name)));
            var active = boss.gameObject.activeInHierarchy;
            boss.ApplyExtraDamage(100000);
            return StepResult.Succeeded($"health {boss.hp}, dead {boss.isDead}, active before damage {active}");
        }
    }
}
