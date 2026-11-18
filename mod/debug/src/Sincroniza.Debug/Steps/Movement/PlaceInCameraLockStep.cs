using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    public sealed class PlaceInCameraLockStep : IStep, IForcedStep
    {
        public string Description => "place the living knight inside the nearest camera lock";
        public void Start() { }

        public StepResult Poll()
        {
            var hero = HeroController.instance;
            var area = Object.FindObjectsOfType<CameraLockArea>().Select(lockArea => lockArea.GetComponent<Collider2D>())
                .Where(collider => collider != null && collider.enabled)
                .OrderBy(collider => Vector2.SqrMagnitude(collider.bounds.center - hero.transform.position)).FirstOrDefault();
            if (area == null) return StepResult.Failed("no active camera lock collider");
            if (!area.OverlapPoint(area.bounds.center)) return StepResult.Failed("camera lock centre is outside its collider");
            hero.RelinquishControl();
            hero.IgnoreInputWithoutReset();
            hero.AffectedByGravity(false);
            hero.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
            hero.GetComponent<Rigidbody2D>().isKinematic = true;
            hero.transform.position = area.bounds.center;
            return StepResult.Succeeded($"{area.gameObject.name}, position {hero.transform.position}");
        }
    }
}
