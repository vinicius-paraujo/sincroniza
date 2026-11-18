namespace Sincroniza.Core.Barrier
{
    /// <summary>A position in a room, in world units.</summary>
    public struct WaitPoint
    {
        public WaitPoint(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float X { get; }
        public float Y { get; }

        // Allow natural spacing on the same platform, without accepting another floor or a room entrance.
        public bool Contains(WaitPoint other) => IsFinite(X) && IsFinite(Y) && IsFinite(other.X) && IsFinite(other.Y)
            && System.Math.Abs(X - other.X) <= 3f && System.Math.Abs(Y - other.Y) <= 1.5f;

        public bool IsValid => IsFinite(X) && IsFinite(Y);
        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
