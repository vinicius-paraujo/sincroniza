using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Puts the knight in the state the game leaves it in after death: invisible, unable to be hit,
    /// without physics or input. This is the state a spectator's own knight would have.
    /// The layer change can be skipped, to compare how each variant affects camera lock areas.
    /// </summary>
    public sealed class SetSpectatorStep : IStep
    {
        // Unity's built-in "Ignore Raycast" layer, the one the game moves the dead knight to.
        private const int IgnoreRaycastLayer = 2;

        private readonly bool _keepLayer;

        public SetSpectatorStep(bool keepLayer)
        {
            _keepLayer = keepLayer;
        }

        public string Description => _keepLayer
            ? "make the knight a spectator, keeping its layer"
            : "make the knight a spectator";

        public void Start()
        {
            var hero = HeroController.instance;
            hero.RelinquishControl();
            hero.StopAnimationControl();
            hero.AffectedByGravity(false);

            var body = hero.GetComponent<Rigidbody2D>();
            body.velocity = Vector2.zero;
            body.isKinematic = true;

            hero.GetComponent<MeshRenderer>().enabled = false;
            if (!_keepLayer)
            {
                hero.gameObject.layer = IgnoreRaycastLayer;
            }
            HeroBox.inactive = true;
            PlayerData.instance.SetBool("isInvincible", true);
        }

        public StepResult Poll() => StepResult.Succeeded(Game.Describe());
    }
}
