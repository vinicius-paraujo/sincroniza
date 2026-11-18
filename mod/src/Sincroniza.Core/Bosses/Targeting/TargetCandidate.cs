namespace Sincroniza.Core.Bosses.Targeting
{
    public sealed class TargetCandidate
    {
        public int Id { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public bool Alive { get; set; }
        public bool Present { get; set; }
        public bool Spectating { get; set; }
    }
}
