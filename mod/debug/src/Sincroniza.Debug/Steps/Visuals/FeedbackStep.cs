using Sincroniza.Client.Feedback;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>Opens the welcome or the bug report message, or selects the bug button, for captures.</summary>
public sealed class FeedbackStep : IStep
{
    private readonly string _kind;
    public FeedbackStep(string kind) => _kind = kind;
    public string Description => $"feedback {_kind}";
    public void Start() { }

    public StepResult Poll()
    {
        FeedbackOverlay overlay = FeedbackOverlay.Instance;
        if (overlay == null) return StepResult.Waiting("waiting for the feedback overlay");
        switch (_kind)
        {
            case "welcome": overlay.ShowWelcome(); break;
            case "report": overlay.ShowReport(); break;
            case "close": overlay.CloseDialog(); break;
            case "select": overlay.SelectBug(); break;
            default: return StepResult.Failed($"unknown feedback kind {_kind}");
        }
        return StepResult.Succeeded();
    }
}
