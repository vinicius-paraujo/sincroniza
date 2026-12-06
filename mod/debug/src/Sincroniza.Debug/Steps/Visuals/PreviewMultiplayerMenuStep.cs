using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

public sealed class PreviewMultiplayerMenuStep : IStep
{
    private readonly string _state;
    public PreviewMultiplayerMenuStep(string state) { _state = state; }
    public string Description => $"show the multiplayer menu state {_state}";
    public void Start() { if (_state == "open") HkmpMenu.Find().Open(); else HkmpMenu.Find().Preview(_state); }
    public StepResult Poll() => StepResult.Succeeded();
}
