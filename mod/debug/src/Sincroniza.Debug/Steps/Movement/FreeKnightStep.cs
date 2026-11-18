using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>Gives back a knight held in place for targeting, so the fight can go on around it.</summary>
    public sealed class FreeKnightStep : IStep
    {
        public string Description => "free the knight held in place";
        public void Start() { }

        public StepResult Poll()
        {
            if (!Game.InGame) return StepResult.Waiting(Game.Describe());
            var hero = HeroController.instance;
            hero.GetComponent<Rigidbody2D>().isKinematic = false;
            hero.AffectedByGravity(true);
            hero.RegainControl();
            return StepResult.Succeeded($"knight {hero.transform.position}");
        }
    }
}
