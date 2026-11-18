using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>Puts the knight at a point of the room and waits until it stands on whatever lies beneath.</summary>
    public sealed class PlaceKnightStep : IStep
    {
        private readonly float _x, _y;
        private bool _placed;
        private float _since;

        public PlaceKnightStep(float x, float y)
        {
            _x = x;
            _y = y;
        }

        public string Description => $"place the knight at ({_x}, {_y})";
        public void Start() { }

        public StepResult Poll()
        {
            var hero = HeroController.instance;
            if (hero == null || !Game.InControl) return StepResult.Waiting(Game.Describe());
            if (!_placed)
            {
                _placed = true;
                hero.transform.position = new Vector3(_x, _y, hero.transform.position.z);
                var body = hero.GetComponent<Rigidbody2D>();
                if (body != null) body.velocity = Vector2.zero;
                // Moved by hand, the knight would keep believing it stands where it was, and a knight on the ground
                // is not pulled down: it would float at the new height instead of falling to the floor beneath.
                hero.cState.onGround = false;
                hero.AffectedByGravity(true);
                return StepResult.Waiting("placed");
            }
            _since += Time.deltaTime;
            var at = (Vector2)hero.transform.position;
            return _since > 0.5f && hero.cState.onGround ? StepResult.Succeeded($"standing at ({at.x:F2}, {at.y:F2})") : StepResult.Waiting("falling");
        }
    }
}
