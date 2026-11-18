using System.Reflection;
using GlobalEnums;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>Checks that the native damage entry points work again after the barrier releases.</summary>
    public sealed class ReleasedDamageStep : IStep, IForcedStep
    {
        private readonly string _boss;
        public ReleasedDamageStep(string boss) { _boss = boss; }
        public string Description => $"verify released damage in both directions on {_boss}";
        public void Start() { }
        public StepResult Poll()
        {
            if (!Game.InControl || !HkmpMenu.Find().ClientManager.IsSceneHost)
                return StepResult.Waiting("waiting for native control on the scene host");
            var boss = EnemyObservation.Find(_boss);
            if (boss == null || boss.IsInvincible || BarrierProbe.Client.WaitingAt != null)
                return StepResult.Waiting("waiting for the boss's native vulnerable state");
            var hero = HeroController.instance;
            if (PlayerData.instance.GetBool("isInvincible")) return StepResult.Failed("global invincibility survived release");
            var beforeBoss = boss.hp;
            var beforeHero = PlayerData.instance.health;
            var source = new GameObject("Debug Released Damage");
            source.transform.position = hero.transform.position;
            try
            {
                var damage = source.AddComponent<DamageEnemies>();
                damage.attackType = AttackTypes.Nail;
                damage.damageDealt = 10;
                damage.magnitudeMult = 0f;
                // Collision geometry is covered by approachPlayer. This probe isolates restoration of damage dispatch.
                typeof(DamageEnemies).GetMethod("DoDamage", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(damage, new object[] { boss.gameObject });
                hero.TakeDamage(boss.gameObject, CollisionSide.other, 1, 1);
            }
            finally { Object.Destroy(source); }
            var detail = $"host boss hp {beforeBoss} -> {boss.hp}, hero hp {beforeHero} -> {PlayerData.instance.health}";
            return boss.hp < beforeBoss && PlayerData.instance.health < beforeHero
                ? StepResult.Succeeded(detail) : StepResult.Failed(detail);
        }
    }
}
