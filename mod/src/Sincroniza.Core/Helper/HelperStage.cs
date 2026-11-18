namespace Sincroniza.Core.Helper
{
    /// <summary>Where a Helper's journey stands.</summary>
    public enum HelperStage
    {
        /// <summary>Carrying the knight to the nearest point of the way out.</summary>
        Carrying,
        /// <summary>
        /// The knight walks the way out on its own; the Helper, having set it down, has flown away, and comes back
        /// only for a knight that gets stuck.
        /// </summary>
        Watching,
        /// <summary>Carrying a knight that got stuck to the end of the way out.</summary>
        Rescuing,
        /// <summary>Flying away.</summary>
        Departing,
        /// <summary>Gone.</summary>
        Done,
    }
}
