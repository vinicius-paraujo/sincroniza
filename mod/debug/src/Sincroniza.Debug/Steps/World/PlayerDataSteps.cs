using System.Collections.Generic;
using System.Linq;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    // Remembers whole-number save fields, so a later step can check how much another player's action changed them.
    public sealed class RecordPlayerDataStep : IStep
    {
        internal static readonly Dictionary<string, int> Recorded = new Dictionary<string, int>();
        private readonly string[] _fields;

        public RecordPlayerDataStep(string[] fields)
        {
            _fields = fields;
        }

        public string Description => $"record {string.Join(", ", _fields)}";

        public void Start()
        {
            foreach (var field in _fields) Recorded[field] = PlayerData.instance.GetInt(field);
        }

        public StepResult Poll() => StepResult.Succeeded(string.Join(", ", _fields.Select(f => $"{f} {Recorded[f]}")));
    }

    // Waits until a recorded field has changed by the expected amount.
    public sealed class PlayerDataDeltaStep : IStep
    {
        private readonly string _field;
        private readonly int _delta;

        public PlayerDataDeltaStep(string field, int delta)
        {
            _field = field;
            _delta = delta;
        }

        public string Description => $"expect {_field} to change by {_delta}";

        public void Start() { }

        public StepResult Poll()
        {
            if (!RecordPlayerDataStep.Recorded.TryGetValue(_field, out var before))
            {
                return StepResult.Failed($"{_field} was not recorded");
            }

            var now = PlayerData.instance.GetInt(_field);
            return now - before == _delta
                ? StepResult.Succeeded($"{_field} {before} -> {now}")
                : StepResult.Waiting($"{_field} {before} -> {now}");
        }
    }

    // Waits until a boolean save field has the expected value, for values that arrive from another player.
    public sealed class PlayerBoolStep : IStep
    {
        private readonly string _field;
        private readonly bool _value;

        public PlayerBoolStep(string field, bool value)
        {
            _field = field;
            _value = value;
        }

        public string Description => $"expect {_field} to be {_value}";

        public void Start() { }

        public StepResult Poll() => PlayerData.instance.GetBool(_field) == _value
            ? StepResult.Succeeded()
            : StepResult.Waiting($"{_field} is {!_value}");
    }
}
