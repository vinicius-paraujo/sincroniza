using UnityEngine;

namespace Sincroniza.Client.Spectating {
    public sealed class SpectatorBody {
        private const int IgnoreRaycastLayer = 2;

        private HeroController _hero;
        private MeshRenderer _renderer;
        private Rigidbody2D _body;

        public void Apply() {
            if (!Resolve()) return;
            _hero.RelinquishControl();
            // Scene entry accepts input even if control was already relinquished before the transition.
            _hero.IgnoreInputWithoutReset();
            _hero.StopAnimationControl();
            _hero.AffectedByGravity(false);
            _hero.gameObject.layer = IgnoreRaycastLayer;
            _renderer.enabled = false;
            _body.velocity = Vector2.zero;
            _body.isKinematic = true;
            HeroBox.inactive = true;
        }

        // The game and HKMP restore parts of the knight on their own; reapply only after something drifted.
        public void Keep() {
            if (!Resolve()) return;
            if (_renderer.enabled || _hero.gameObject.layer != IgnoreRaycastLayer || !_body.isKinematic
                || _body.velocity != Vector2.zero || _hero.acceptingInput || !HeroBox.inactive) {
                Apply();
            }
        }

        private bool Resolve() {
            var hero = HeroController.instance;
            if (hero == null) return false;
            if (hero != _hero) {
                _hero = hero;
                _renderer = hero.GetComponent<MeshRenderer>();
                _body = hero.GetComponent<Rigidbody2D>();
            }

            return true;
        }
    }
}
