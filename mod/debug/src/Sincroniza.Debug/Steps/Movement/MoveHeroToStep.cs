using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Places the knight at the centre of a named object in the room, the way a spectator's knight
    /// would be placed next to the player it follows.
    /// </summary>
    public sealed class MoveHeroToStep : IStep, IForcedStep
    {
        private readonly string _target;
        private readonly float _offsetX;
        private string _failure;
        private Vector3 _destination;

        public MoveHeroToStep(string target, float offsetX = 0f)
        {
            _target = target;
            _offsetX = offsetX;
        }

        public string Description => $"move the knight to {_target}";

        public void Start()
        {
            // A boss body can be inactive until its encounter wakes it; its position is still meaningful.
            var target = GameObject.Find(_target) ?? System.Linq.Enumerable.FirstOrDefault(
                Resources.FindObjectsOfTypeAll<GameObject>(), candidate => candidate.name == _target
                    && (candidate.scene.name == Game.Scene || candidate.scene.name == Game.Scene + "_boss"));
            if (target == null)
            {
                _failure = $"no object named '{_target}' in {Game.Scene}";
                return;
            }

            // A trigger area's centre is its collider's, which may be offset from the object's position.
            var area = target.GetComponent<Collider2D>();
            _destination = area != null ? area.bounds.center : target.transform.position;
            _destination.x += _offsetX;
            _destination.z = HeroController.instance.transform.position.z;
            HeroController.instance.transform.position = _destination;
        }

        public StepResult Poll() =>
            _failure != null
                ? StepResult.Failed(_failure)
                : StepResult.Succeeded($"at {Format.Position(_destination)}");
    }
}
