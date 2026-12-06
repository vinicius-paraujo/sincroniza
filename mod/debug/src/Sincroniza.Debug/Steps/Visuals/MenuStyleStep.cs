using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Shows one of the main menu's backgrounds without saving the choice, so mockups can be compared against each.
/// </summary>
public sealed class MenuStyleStep : IStep
{
    private readonly int _index;
    public MenuStyleStep(int index) => _index = index;
    public string Description => $"main menu background {_index}";
    public void Start() { }
    public StepResult Poll()
    {
        MenuStyles styles = MenuStyles.Instance;
        if (styles == null) return StepResult.Waiting("waiting for the main menu backgrounds");
        if (_index >= styles.styles.Length) return StepResult.Succeeded($"only {styles.styles.Length} backgrounds");
        styles.SetStyle(_index, false, false);
        MenuStyles.MenuStyle style = styles.styles[_index];
        return StepResult.Succeeded($"{style.displayName} (enabled {style.enabled})");
    }
}
