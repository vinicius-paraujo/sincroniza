namespace Sincroniza.Core.Bosses
{
    public sealed class FightEnd
    {
        public FightEndKind Kind { get; set; }
        public string Object { get; set; }
        public string Fsm { get; set; }
        public string State { get; set; }
    }
}
