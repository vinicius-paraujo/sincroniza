namespace Sincroniza.Core.Session
{
    /// <summary>
    /// Accepts announcements only when they are newer than the last one accepted. The network can deliver
    /// two announcements out of order, and the older one must not overwrite the newer.
    /// </summary>
    public sealed class LatestOnly
    {
        private bool _any;
        private uint _last;

        /// <returns>Whether the announcement with this sequence number is newer than every one before it.</returns>
        public bool Accept(uint sequence)
        {
            // Unsigned subtraction keeps the order right when the counter wraps around.
            if (_any && (int)(sequence - _last) <= 0)
            {
                return false;
            }

            _any = true;
            _last = sequence;
            return true;
        }

        /// <summary>A new connection starts a new sequence on the server.</summary>
        public void Reset() => _any = false;
    }
}
