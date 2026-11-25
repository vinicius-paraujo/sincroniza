using System.IO;
using InControl;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// An extra binding that always reads as pressed. Added to one of the game's actions, it presses that button as a
/// real one would; removed, it leaves the player's saved controls untouched.
/// </summary>
internal sealed class ScenarioBinding : BindingSource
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
