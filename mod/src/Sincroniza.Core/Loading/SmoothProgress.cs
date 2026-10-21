using System;

namespace Sincroniza.Core.Loading {
    /// <summary>
    /// Follows a progress value that advances in uneven steps, so a bar glides towards it instead of jumping.
    /// The shown value never goes back and never passes the target.
    /// </summary>
    public sealed class SmoothProgress {
        private const float Decay = 16f;

        public float Shown { get; private set; }

        public void Advance(float target, float deltaSeconds) {
            target = Math.Max(0f, Math.Min(1f, target));
            if (target <= Shown) {
                return;
            }

            // Exponential approach: frame-rate independent and fast when the gap is large.
            Shown = target + (Shown - target) * (float) Math.Exp(-Decay * deltaSeconds);
        }
    }
}
