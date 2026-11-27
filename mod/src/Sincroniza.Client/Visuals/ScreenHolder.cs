using System;

namespace Sincroniza.Client.Visuals;

/// <summary>
/// Keeps the visuals screen together with the interface it was built in. The screen lives inside the game's interface,
/// which the game destroys and rebuilds; a screen is only handed out while it belongs to the current interface.
/// </summary>
internal sealed class ScreenHolder
{
    private readonly VisualTrace _trace;
    private VisualMenuView _view;
    private UIManager _builtIn;

    public ScreenHolder(VisualTrace trace) => _trace = trace;

    /// <summary>The screen of the current interface, built now if the held one belongs to another or no longer exists.</summary>
    public VisualMenuView Current(UIManager ui, Func<VisualMenuView> build)
    {
        if (IsCurrent(ui)) return _view;
        bool replaced = _view != null;
        Discard();
        _view = build();
        _builtIn = ui;
        _trace.ScreenBuilt(replaced);
        return _view;
    }

    /// <summary>The held screen, only while it belongs to the current interface.</summary>
    public VisualMenuView Held(UIManager ui) => IsCurrent(ui) ? _view : null;

    public void Discard()
    {
        if (_view != null && LiveObject.Exists(_view.Screen)) UnityEngine.Object.Destroy(_view.Screen.gameObject);
        _view = null;
        _builtIn = null;
    }

    private bool IsCurrent(UIManager ui) => _view != null && LiveObject.Exists(ui) && ui == _builtIn && LiveObject.Exists(_view.Screen);
}
