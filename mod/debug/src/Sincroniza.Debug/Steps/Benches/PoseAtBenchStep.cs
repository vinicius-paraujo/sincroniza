using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    // Holds the knight in an animation pose beside the room's bench, for captures of how seats could look.
    public sealed class PoseAtBenchStep : IStep, IForcedStep
    {
        private readonly string _clip;
        private readonly float _offset;
        private readonly bool _faceRight;

        public PoseAtBenchStep(string clip, float offset, bool faceRight)
        {
            _clip = clip;
            _offset = offset;
            _faceRight = faceRight;
        }

        public string Description => $"pose the knight as {_clip} at {_offset} from the bench";

        public void Start() { }

        public StepResult Poll()
        {
            var bench = GameObject.Find("RestBench");
            var hero = HeroController.instance;
            if (bench == null || hero == null) return StepResult.Waiting("waiting for the bench");

            hero.RelinquishControl();
            hero.StopAnimationControl();
            hero.AffectedByGravity(false);
            var body = hero.GetComponent<Rigidbody2D>();
            body.velocity = Vector2.zero;
            body.isKinematic = true;
            if (_faceRight) hero.FaceRight(); else hero.FaceLeft();
            var position = hero.transform.position;
            hero.transform.position = new Vector3(bench.transform.position.x + _offset, position.y, position.z);
            hero.GetComponent<tk2dSpriteAnimator>().Play(_clip);
            return StepResult.Succeeded($"bench at {bench.transform.position.x}, knight at {hero.transform.position}");
        }
    }
}
