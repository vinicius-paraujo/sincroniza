using UnityEngine;

namespace Sincroniza.Client.Barrier {
    /// <summary>
    /// Keeps the knight still and unharmed while it waits, and gives it back exactly as it was.
    /// </summary>
    public sealed class HeroFreeze {
        private bool _frozen;
        private bool _wasInvincible;

        public void Freeze() {
            var hero = HeroController.instance;
            if (_frozen || hero == null) {
                return;
            }

            _frozen = true;
            _wasInvincible = PlayerData.instance.GetBool("isInvincible");
            hero.RelinquishControl();
            hero.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
            PlayerData.instance.SetBool("isInvincible", true);
        }

        public void Unfreeze() {
            var hero = HeroController.instance;
            if (!_frozen) {
                return;
            }

            _frozen = false;
            if (hero != null) {
                hero.RegainControl();
            }

            PlayerData.instance.SetBool("isInvincible", _wasInvincible);
        }
    }
}
