using UnityEngine;

namespace Sincroniza.Debug {
    /// <summary>
    /// Rejects states a player cannot reach, so a result obtained from one is not read as evidence about play.
    /// </summary>
    public sealed class HeroGuard {
        private const int TerrainLayer = 8;
        private const float MaxSpeed = 40f;
        private const float JumpMargin = 1f;

        private readonly bool _allowInvincible;
        private Vector2 _last;
        private float _lastTime = -1f;

        public HeroGuard(bool allowInvincible) { _allowInvincible = allowInvincible; }

        public string Violation() {
            var hero = HeroController.instance;
            if (hero == null || GameManager.instance == null || GameManager.instance.IsInSceneTransition) return Reset();
            var state = hero.cState;
            if (state.transitioning || state.dead || state.hazardDeath || state.hazardRespawning) return Reset();

            var position = (Vector2) hero.transform.position;
            var now = Time.unscaledTime;
            var moved = _lastTime < 0f ? 0f : Vector2.Distance(position, _last);
            var limit = MaxSpeed * (now - _lastTime) + JumpMargin;
            _last = position;
            _lastTime = now;

            if (moved > limit) return $"knight jumped {moved:F2} units";
            if (hero.GetComponent<Rigidbody2D>().isKinematic) return "knight is kinematic";
            if (!_allowInvincible && PlayerData.instance.GetBool("isInvincible")) return "knight is invincible";
            if (Physics2D.OverlapPoint(hero.GetComponent<Collider2D>().bounds.center, 1 << TerrainLayer) != null)
                return $"knight is inside terrain at {position}";
            return null;
        }

        private string Reset() {
            _lastTime = -1f;
            return null;
        }
    }
}
