using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    public sealed class TargetingPlacementStep : IStep, IForcedStep
    {
        private readonly string _boss;
        private readonly float _offset;

        public TargetingPlacementStep(string boss, float offset)
        {
            _boss = boss;
            _offset = offset;
        }

        public string Description => $"place the knight {_offset} units from {_boss}";

        public void Start() { }

        public StepResult Poll()
        {
            var boss = Object.FindObjectsOfType<HealthManager>(true).FirstOrDefault(h => h.gameObject.name == _boss);
            if (boss == null || !Game.InGame) return StepResult.Waiting($"waiting for {_boss}");

            var hero = HeroController.instance;
            hero.RelinquishControl();
            hero.AffectedByGravity(false);
            hero.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
            hero.GetComponent<Rigidbody2D>().isKinematic = true;
            PlayerData.instance.SetBool("isInvincible", true);
            hero.transform.position = boss.transform.position + new Vector3(_offset, 0, 0);
            return StepResult.Succeeded($"knight {hero.transform.position}, boss {boss.transform.position}");
        }
    }
}
