using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Changes a save field in memory only, for example to bring a defeated boss back for a test.
    /// Saving is off during scenarios, so the save file is never touched.
    /// </summary>
    public sealed class SetPlayerBoolStep : IStep
    {
        private readonly string _field;
        private readonly bool _value;

        public SetPlayerBoolStep(string field, bool value)
        {
            _field = field;
            _value = value;
        }

        public string Description => $"set {_field} to {_value}";

        public void Start() => PlayerData.instance.SetBool(_field, _value);

        public StepResult Poll() =>
            PlayerData.instance.GetBool(_field) == _value
                ? StepResult.Succeeded()
                : StepResult.Failed($"{_field} did not change");
    }
}
