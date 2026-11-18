namespace Sincroniza.Core.Bosses
{
    /// <summary>A state machine of an object, by the object's name and the machine's.</summary>
    public sealed class LateMachine
    {
        public string Object { get; set; }
        public string Fsm { get; set; }
    }
}
