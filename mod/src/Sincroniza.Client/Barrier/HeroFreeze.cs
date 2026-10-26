using UnityEngine;

namespace Sincroniza.Client.Barrier {
    /// <summary>
    /// Keeps the knight still and unharmed while it waits, and gives it back exactly as it was.
    /// </summary>
    public sealed class HeroFreeze {
        private bool _frozen;
        private bool _wasInvincible;
        private Rigidbody2D _body;
        private RigidbodyConstraints2D _constraints;

        public bool Frozen => _frozen;

        /// <summary>
        /// Takes input away and protects the knight, but lets a dash or a fall finish. A knight that still has to
        /// walk to the waiting point keeps its movement, which the walk drives, until <see cref="Hold"/>.
        /// </summary>
        public void Freeze(bool walking = false) {
            var hero = HeroController.instance;
            if (_frozen || hero == null) {
                return;
            }

            _frozen = true;
            _wasInvincible = PlayerData.instance.GetBool("isInvincible");
            if (walking) hero.IgnoreInput(); else hero.RelinquishControl();
            _body = hero.GetComponent<Rigidbody2D>();
            _constraints = _body.constraints;
            PlayerData.instance.SetBool("isInvincible", true);
        }

        /// <summary>Takes the movement away too, once a walking knight has arrived.</summary>
        public void Hold() {
            if (_frozen && HeroController.instance != null) HeroController.instance.RelinquishControl();
        }

        /// <summary>Stops the knight where it settled.</summary>
        public void Pin() {
            if (!_frozen || _body == null) return;
            _body.velocity = Vector2.zero;
            // A waking hit can happen in mid-air; removing input alone does not stop gravity.
            _body.constraints = RigidbodyConstraints2D.FreezeAll;
        }

        public void Unfreeze() {
            var hero = HeroController.instance;
            if (!_frozen) {
                return;
            }

            _frozen = false;
            if (_body != null) _body.constraints = _constraints;
            _body = null;
            if (hero != null) {
                hero.RegainControl();
                hero.AcceptInput();
            }

            PlayerData.instance.SetBool("isInvincible", _wasInvincible);
        }
    }
}
