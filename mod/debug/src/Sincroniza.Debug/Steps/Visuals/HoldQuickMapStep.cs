using System.IO;
using InControl;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Holds or releases the quick map as a player would: while held, the game's quick map action has an extra binding
/// that reads as pressed, so everything that listens for the button reacts as it does to a real one. The binding is
/// removed on release, so it never reaches the player's saved controls.
/// </summary>
public sealed class HoldQuickMapStep : IStep
{
    private static readonly HeldBinding s_binding = new();

    private readonly bool _hold;

    public HoldQuickMapStep(bool hold)
    {
        _hold = hold;
    }

    public string Description => _hold ? "hold the quick map" : "release the quick map";

    public void Start()
    {
        PlayerAction quickMap = InputHandler.Instance.inputActions.quickMap;
        if (_hold && !quickMap.HasBinding(s_binding)) quickMap.AddBinding(s_binding);
        if (!_hold) quickMap.RemoveBinding(s_binding);
    }

    public StepResult Poll() =>
        InputHandler.Instance.inputActions.quickMap.IsPressed == _hold
            ? StepResult.Succeeded()
            : StepResult.Waiting("the quick map action has not changed yet");

    private sealed class HeldBinding : BindingSource
    {
        public override string Name => "Scenario";
        public override string DeviceName => "Scenario";
        public override InputDeviceClass DeviceClass => InputDeviceClass.Keyboard;
        public override InputDeviceStyle DeviceStyle => InputDeviceStyle.Unknown;
        public override BindingSourceType BindingSourceType => BindingSourceType.KeyBindingSource;

        public override float GetValue(InputDevice inputDevice) => 1f;
        public override bool GetState(InputDevice inputDevice) => true;
        public override bool Equals(BindingSource other) => ReferenceEquals(this, other);
        public override bool Equals(object other) => ReferenceEquals(this, other);
        public override int GetHashCode() => 0;
        public override void Save(BinaryWriter writer) { }
        public override void Load(BinaryReader reader, ushort dataFormatVersion) { }
    }
}
