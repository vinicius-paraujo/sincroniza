using System.Globalization;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Gives a fight's waiting area the limits set in the recorder, as normal play from the recorder does, so a test
    /// meets the same area a player marked.
    /// </summary>
    public sealed class SetWaitAreaStep : IStep
    {
        private readonly string _fight;
        private readonly float _height, _raise, _left, _right;

        public SetWaitAreaStep(string fight, float height, float raise, float left, float right)
        {
            _fight = fight;
            _height = height;
            _raise = raise;
            _left = left;
            _right = right;
        }

        public string Description => $"set the waiting area of {_fight}";
        public void Start() { }

        public StepResult Poll()
        {
            var client = BarrierProbe.Client;
            if (client == null) return StepResult.Waiting("waiting for the barrier client");
            var starts = Modding.ReflectionHelper.GetField<Sincroniza.Client.Barrier.BarrierClient, Sincroniza.Client.Barrier.FightStarts>(client, "_starts");
            var gate = starts?.Fight(_fight)?.WaitGate;
            if (gate == null) return StepResult.Failed($"{_fight} has no waiting gate");
            gate.Height = _height;
            gate.Raise = _raise;
            gate.WidenLeft = _left;
            gate.WidenRight = _right;
            return StepResult.Succeeded(string.Format(CultureInfo.InvariantCulture, "height {0}, base +{1}, left {2}, right {3}", _height, _raise, _left, _right));
        }
    }
}
