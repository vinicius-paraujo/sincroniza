namespace Sincroniza.Core.Bosses
{
    public enum FightEndKind
    {
        /// <summary>The fight ends when a state machine enters a state.</summary>
        FsmState,

        /// <summary>The fight ends when every boss object is defeated.</summary>
        BossesDefeated,
    }
}
