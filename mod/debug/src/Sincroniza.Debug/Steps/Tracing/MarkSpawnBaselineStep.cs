using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>Marks the bodies switched on now, so that the next spawn survey counts only what comes after.</summary>
public sealed class MarkSpawnBaselineStep : IStep
{
    public string Description => "mark the bodies in play before a spawn survey";
    public void Start() { }

    public StepResult Poll()
    {
        if (!Game.InGame) return StepResult.Waiting(Game.Describe());
        SurveySpawnsStep.MarkBaseline();
        return StepResult.Succeeded("baseline marked");
    }
}
