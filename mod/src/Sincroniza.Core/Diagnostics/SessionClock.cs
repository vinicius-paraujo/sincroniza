namespace Sincroniza.Core.Diagnostics
{
    /// <summary>Maps a monotonic local clock to server time using the lowest recent round trip.</summary>
    public sealed class SessionClock
    {
        private double _offset, _last;
        public bool Ready { get; private set; }
        public double Uncertainty { get; private set; }
        public bool Observe(double sent, double received, double server)
        {
            var rtt = received - sent;
            if (!FlightBuffer.Finite(sent) || !FlightBuffer.Finite(received) || !FlightBuffer.Finite(server)
                || rtt < 0 || rtt > 10 || server < 0) return false;
            if (!Ready || rtt / 2 <= Uncertainty || received - _last > 30)
            {
                _offset = server - (sent + received) / 2;
                Uncertainty = rtt / 2; _last = received; Ready = true;
            }
            return true;
        }
        public double ServerTime(double local) => local + _offset;
        public void Reset() { Ready = false; _offset = _last = Uncertainty = 0; }
    }
}
