using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Opens one of the game's own menus by the UIManager method its button calls, such as UIGoToOptionsMenu, so the
/// native screens can be captured as references.
/// </summary>
public sealed class UiMenuStep : IStep
{
    private readonly string _method;
    public UiMenuStep(string method) => _method = method;
    public string Description => $"game menu {_method}";
    public void Start() { }
    public StepResult Poll()
    {
        UIManager ui = UIManager.instance;
        if (ui == null) return StepResult.Waiting("waiting for the interface");
        System.Reflection.MethodInfo method = typeof(UIManager).GetMethod(_method, System.Type.EmptyTypes);
        if (method == null) return StepResult.Failed($"UIManager has no {_method}()");
        method.Invoke(ui, null);
        return StepResult.Succeeded();
    }
}
