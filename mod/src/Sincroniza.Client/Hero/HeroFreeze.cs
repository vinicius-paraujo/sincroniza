using UnityEngine;

namespace Sincroniza.Client.Hero
{
    /// <summary>
    /// Keeps the knight still and unharmed while it waits, and gives it back exactly as it was.
    /// </summary>
    public sealed class HeroFreeze
    {
        private bool _frozen;

        // A knight caught in mid-air keeps its jump until it lands; taking control away there would stop it dead in
        // the air, where an enemy can still reach it.
        private bool _landing;
        private bool _wasInvincible;
        private Rigidbody2D _body;
        private RigidbodyConstraints2D _constraints;

        public bool Frozen => _frozen;

        /// <summary>
        /// Takes input away and protects the knight, but lets a dash or a fall finish. A knight that still has to
        /// walk to the waiting point keeps its movement, which the walk drives, until <see cref="Hold"/>; one in the
        /// air keeps its jump until it lands.
        /// </summary>
        public void Freeze(bool walking = false)
        {
            var hero = HeroController.instance;
            if (_frozen || hero == null)
            {
                return;
            }

            _frozen = true;
            _wasInvincible = PlayerData.instance.GetBool("isInvincible");
            if (walking) hero.IgnoreInput();
            else if (!hero.cState.onGround) _landing = true;
            else hero.RelinquishControl();
            _body = hero.GetComponent<Rigidbody2D>();
            _constraints = _body.constraints;
            PlayerData.instance.SetBool("isInvincible", true);
        }

        /// <summary>Takes the movement away too, once a walking knight has arrived.</summary>
        public void Hold()
        {
            var hero = HeroController.instance;
            if (!_frozen || hero == null) return;
            if (_landing && !hero.cState.onGround) return;
            _landing = false;
            hero.RelinquishControl();
        }

        /// <summary>
        /// Lets the walk move a frozen knight that started its wait outside the gates; the player still has no
        /// control, through <see cref="HeroLock"/>, until <see cref="Hold"/>.
        /// </summary>
        public void Steer()
        {
            var hero = HeroController.instance;
            if (!_frozen || hero == null) return;
            _landing = false;
            hero.RegainControl();
            hero.AcceptInput();
            HeroLock.Lock();
        }

        /// <summary>Stops the knight where it settled.</summary>
        public void Pin()
        {
            if (!_frozen || _body == null) return;
            // One that never landed, such as on a wall, is held where it is all the same.
            if (_landing && HeroController.instance != null) HeroController.instance.RelinquishControl();
            _landing = false;
            _body.velocity = Vector2.zero;
            // A waking hit can happen in mid-air; removing input alone does not stop gravity.
            _body.constraints = RigidbodyConstraints2D.FreezeAll;
        }

        /// <summary>
        /// Gives movement back to a knight that waits behind Sincroniza's gates, which keep it inside instead.
        /// It stays protected until <see cref="Unfreeze"/>.
        /// </summary>
        public void Loosen()
        {
            var hero = HeroController.instance;
            if (!_frozen || hero == null) return;
            _landing = false;
            if (_body != null) _body.constraints = _constraints;
            hero.RegainControl();
            hero.AcceptInput();
        }

        public void Unfreeze()
        {
            var hero = HeroController.instance;
            if (!_frozen)
            {
                return;
            }

            _frozen = false;
            _landing = false;
            if (_body != null) _body.constraints = _constraints;
            _body = null;
            if (hero != null)
            {
                hero.RegainControl();
                hero.AcceptInput();
            }

            PlayerData.instance.SetBool("isInvincible", _wasInvincible);
        }
    }
}
