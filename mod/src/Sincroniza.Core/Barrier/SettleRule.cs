namespace Sincroniza.Core.Barrier
{
    /// <summary>
    /// Decides when a knight that reached a fight start may be frozen. Freezing mid-dash or mid-air would
    /// keep it there for the whole wait, and its position would be a poor point for the others.
    /// </summary>
    public static class SettleRule
    {
        // A knight that never lands, such as one hanging on a wall, is frozen where it is after this.
        public const float LimitSeconds = 3f;

        public static bool IsSettled(bool onGround, bool floorBeneath, bool dashing, bool attacking, bool recoiling, float elapsedSeconds) =>
            elapsedSeconds >= LimitSeconds || (onGround && floorBeneath && !dashing && !attacking && !recoiling);
    }
}
