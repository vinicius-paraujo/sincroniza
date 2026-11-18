using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Reports an object's colliders and layer next to the knight's, to explain why a trigger did or did not fire.
    /// </summary>
    public sealed class DescribeObjectStep : IStep
    {
        private readonly string _object;

        public DescribeObjectStep(string obj) { _object = obj; }

        public string Description => $"describe {_object} and the knight";
        public void Start() { }

        public StepResult Poll()
        {
            var target = Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(o => o.name == _object && o.scene.name == Game.Scene);
            var hero = HeroController.instance;
            if (target == null || hero == null) return StepResult.Failed($"{_object} or the knight not found in {Game.Scene}");
            string Colliders(GameObject o) => string.Join("; ", o.GetComponents<Collider2D>().Select(c =>
                $"{c.GetType().Name} enabled {c.enabled} trigger {c.isTrigger} bounds {c.bounds.min:F1}-{c.bounds.max:F1}"));
            var body = hero.GetComponent<Rigidbody2D>();
            return StepResult.Succeeded($"{_object}: active {target.activeInHierarchy}, layer {target.layer}, {Colliders(target)} | " +
                $"knight: at {(Vector2)hero.transform.position}, layer {hero.gameObject.layer}, {Colliders(hero.gameObject)}, " +
                $"body simulated {body?.simulated} kinematic {body?.isKinematic} constraints {body?.constraints}");
        }
    }
}
