namespace Sincroniza.Core.Bosses.Retreat
{
    /// <summary>
    /// One place a player passed while recording the way out of an arena. Positions are kept rather than keys,
    /// so a replay corrects itself at every point instead of adding up small differences; the abilities the
    /// player used are kept where they began, since some ways out need a dash or a double jump.
    /// </summary>
    public sealed class RetreatPoint
    {
        public float X { get; set; }
        public float Y { get; set; }

        /// <summary>The knight stood on the ground here, so a replay can begin from this point.</summary>
        public bool Grounded { get; set; }

        /// <summary>
        /// The horizontal direction the player held from here on: -1, 0 or 1. In the air the knight goes where the
        /// player holds, not towards a place, so a jump is replayed with the direction held rather than aimed at
        /// the points it passes. Null in recordings made before it was kept.
        /// </summary>
        public float? Input { get; set; }

        /// <summary>Where the knight faced, which sets the direction of a dash begun here.</summary>
        public bool FacingRight { get; set; }

        /// <summary>The recorded jump began here.</summary>
        public bool Jump { get; set; }

        /// <summary>
        /// For a jump, wall jump or double jump begun here, how long the player held the button, in seconds, which
        /// sets how high it goes. A replay that
        /// takes off a little later than the player did still jumps as high, where letting go at the place the
        /// player let go would cut it short. Null in recordings made before it was kept.
        /// </summary>
        public float? Hold { get; set; }

        /// <summary>The recorded jump was let go here, which sets its height.</summary>
        public bool Release { get; set; }

        public bool Dash { get; set; }

        /// <summary>
        /// The dash began from a wall the knight clung to. The game turns a knight round before dashing off a
        /// wall, so a replay must be on the wall when it dashes, or the dash goes the other way.
        /// </summary>
        public bool FromWall { get; set; }

        public bool DoubleJump { get; set; }
        public bool WallJump { get; set; }

        public bool Acts => Jump || Release || Dash || DoubleJump || WallJump;
    }
}
