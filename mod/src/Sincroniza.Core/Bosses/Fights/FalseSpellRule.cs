namespace Sincroniza.Core.Bosses.Fights
{
    /// <summary>
    /// What a game does when another player in the Soul Master's room takes the false spell. Every living knight
    /// takes its own, so all of them fall together. A room host that is only watching takes none, so the floor its
    /// game owns would never break and the second form would wait for a knight it no longer has; it starts both itself.
    /// </summary>
    public static class FalseSpellRule
    {
        // A knight that never saw its spell show up, as happens in a game that does not host the room, takes it
        // all the same; only one already taken is left alone.
        public static bool TakesSpell(bool inRoom, bool spectating, bool spellTaken) =>
            inRoom && !spectating && !spellTaken;

        public static bool StartsSecondForm(bool inRoom, bool spectating, bool sceneHost) =>
            inRoom && spectating && sceneHost;
    }
}
