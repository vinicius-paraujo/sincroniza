namespace Sincroniza.Core.Bosses.Retreat
{
    /// <summary>What the knight is doing on one frame of a recording.</summary>
    public struct RetreatSample
    {
        public float X;
        public float Y;
        public bool Grounded;
        public bool FacingRight;
        public bool Jumping;
        public bool Dashing;
        public bool DoubleJumping;
        public bool WallJumping;
        public bool WallSliding;

        /// <summary>The horizontal direction held, -1, 0 or 1.</summary>
        public float Input;

        /// <summary>Seconds since the recording began.</summary>
        public float Time;

        /// <summary>
        /// The jump button is held. The game's jumping state ends on its own while the knight still rises for as
        /// long as the button stays down, so the button, not the state, says how high a jump went.
        /// </summary>
        public bool JumpHeld;
    }
}
