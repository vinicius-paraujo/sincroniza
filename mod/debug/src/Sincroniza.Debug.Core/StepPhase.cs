namespace Sincroniza.Debug.Core
{
    /// <summary>
    /// What a step is for. Arrange may take shortcuts, because it only sets the stage; Act is what the scenario
    /// claims to prove, so it must be what a player can do.
    /// </summary>
    public enum StepPhase
    {
        Undeclared,
        Arrange,
        Act,
    }

    /// <summary>Marks a step that overrides the game, such as moving the knight or dealing damage directly.</summary>
    public interface IForcedStep { }
}
