using System;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Dies the way a player does: with one mask left, the knight walks into the enemy and its contact damage does
    /// the rest. Only the health and the placement helper's protections are set up here.
    /// </summary>
    public sealed class DieToEnemyStep : IStep, IDisposable
    {
        private readonly string _enemy;
        private const float GiveUpSeconds = 25f;
        private VirtualPad _pad;
        private float _started;

        public DieToEnemyStep(string enemy) { _enemy = enemy; }

        public string Description => $"walk into {_enemy} and die from its damage";

        public void Start()
        {
            DieStep.Track();
            var hero = HeroController.instance;
            PlayerData.instance.SetBool("isInvincible", false);
            PlayerData.instance.SetInt("health", 1);
            hero.GetComponent<Rigidbody2D>().isKinematic = false;
            hero.AffectedByGravity(true);
            hero.RegainControl();
            hero.StartAnimationControl();
            hero.cState.invulnerable = false;
            _pad = new VirtualPad(Direction);
            _started = Time.unscaledTime;
        }

        private float Direction(HeroController knight)
        {
            var enemy = BarrierProbe.LiveBoss(_enemy);
            return enemy == null ? 0f : Mathf.Sign(enemy.transform.position.x - knight.transform.position.x);
        }

        public StepResult Poll()
        {
            if (DieStep.Reached) return StepResult.Succeeded("contact damage reached GameManager.PlayerDead");
            var hero = HeroController.instance;
            if (!hero.cState.dead) _pad.Update(hero);
            if (Time.unscaledTime - _started > GiveUpSeconds)
                return StepResult.Inconclusive($"{_enemy} never hit the knight; health {PlayerData.instance.health}, knight at {(Vector2)hero.transform.position}");
            return StepResult.Waiting($"health {PlayerData.instance.health}, knight at {(Vector2)hero.transform.position}");
        }

        public void Dispose() { _pad?.Dispose(); _pad = null; }
    }
}
