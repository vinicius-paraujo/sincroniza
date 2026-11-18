namespace Sincroniza.Core.Helper
{
    /// <summary>
    /// What other players need to draw a Helper's change on their own: the flight is fully determined by these
    /// points, so nothing is sent while it plays.
    /// </summary>
    public struct HelperMessage
    {
        public HelperMessageKind Kind;
        public float FromX, FromY, ToX, ToY, StartX, StartY;
    }
}
