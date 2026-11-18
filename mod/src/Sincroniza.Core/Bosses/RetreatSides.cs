namespace Sincroniza.Core.Bosses
{
    public static class RetreatSides
    {
        /// <summary>The side of the arena a knight came in from, by where the door it entered through stands.</summary>
        public static RetreatSide Entered(float doorX, float arenaCentreX) => doorX < arenaCentreX ? RetreatSide.Left : RetreatSide.Right;
    }
}
