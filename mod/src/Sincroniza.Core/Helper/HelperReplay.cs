namespace Sincroniza.Core.Helper
{
    /// <summary>
    /// Another player's Helper, drawn from the changes that player's game announced: each carry plays from its
    /// points and duration, the Helper hovers where it let go until told to leave, and then flies away.
    /// </summary>
    public sealed class HelperReplay
    {
        private HelperFlight _flight;
        private float _elapsed;
        private bool _departing;
        private float _departX, _departY;

        /// <summary>False once the Helper has flown away, or before it ever appeared.</summary>
        public bool Visible { get; private set; }

        public void Receive(HelperMessage message)
        {
            _elapsed = 0f;
            Visible = true;
            if (message.Kind == HelperMessageKind.Carry)
            {
                _departing = false;
                _flight = new HelperFlight(message.FromX, message.FromY, message.ToX, message.ToY, message.StartX, message.StartY);
                return;
            }
            _departing = true;
            _departX = message.FromX;
            _departY = message.FromY;
        }

        public void Advance(float seconds)
        {
            if (!Visible) return;
            _elapsed += seconds;
            if (_departing && _elapsed >= HelperFlight.DepartSeconds) Visible = false;
        }

        public HelperPose Pose => _departing
            ? HelperFlight.Departing(_departX, _departY, _elapsed) ?? new HelperPose { HelperX = _departX, HelperY = _departY + HelperFlight.ArrivalHeight }
            : _flight?.At(_elapsed) ?? default(HelperPose);
    }
}
