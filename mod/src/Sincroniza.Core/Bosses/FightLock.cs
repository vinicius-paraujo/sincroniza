namespace Sincroniza.Core.Bosses
{
    public sealed class FightLock
    {
        /// <summary>The object whose state machines ignore the event.</summary>
        public string Object { get; set; }

        /// <summary>The event that is dropped, such as the hit that breaks the object.</summary>
        public string Event { get; set; }

        public LockUntil Until { get; set; }
    }
}
