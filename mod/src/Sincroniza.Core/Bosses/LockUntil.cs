namespace Sincroniza.Core.Bosses
{
    /// <summary>When a lock lets its event through again.</summary>
    public enum LockUntil
    {
        /// <summary>Once the fight has begun for everyone: its start has left its first state and is no longer held.</summary>
        Start,

        /// <summary>Once the fight's end state has been reached.</summary>
        End,
    }
}
