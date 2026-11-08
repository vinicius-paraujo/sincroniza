namespace Sincroniza.Core.Helper {
    /// <summary>Where a Helper's journey stands.</summary>
    public enum HelperStage {
        /// <summary>Carrying the knight to the nearest point of the way out.</summary>
        Carrying,
        /// <summary>
        /// The knight walks the way out on its own; the Helper, having set it down, has flown away, and comes back
        /// only for a knight that gets stuck.
        /// </summary>
        Watching,
        /// <summary>Carrying a knight that got stuck to the end of the way out.</summary>
        Rescuing,
        /// <summary>Flying away.</summary>
        Departing,
        /// <summary>Gone.</summary>
        Done,
    }

    /// <summary>
    /// The Helper's part in one knight's way out of a wait: it first sets the knight down on the nearest point of
    /// the recorded way and flies away, leaving the knight to walk on alone; only a knight that gets stuck is
    /// fetched again, once, and carried to the way's end. Each change worth showing other players is announced through <see cref="Announced"/>.
    /// </summary>
    public sealed class HelperJourney {
        private float _elapsed;
        private float _departX, _departY;

        public HelperJourney(float knightX, float knightY, float nearestX, float nearestY, float endX, float endY) {
            EndX = endX;
            EndY = endY;
            Flight = new HelperFlight(knightX, knightY, nearestX, nearestY);
            Stage = HelperStage.Carrying;
            Announce(HelperMessageKind.Carry);
        }

        public float EndX { get; }
        public float EndY { get; }

        public HelperStage Stage { get; private set; }

        /// <summary>The carry under way, or the last one.</summary>
        public HelperFlight Flight { get; private set; }

        /// <summary>The latest change for other players, set when it happens and cleared once taken.</summary>
        public HelperMessage? Announced { get; private set; }

        public HelperMessage? TakeAnnounced() {
            var message = Announced;
            Announced = null;
            return message;
        }

        /// <summary>True while the Helper holds the knight, which then goes only where the Helper takes it.</summary>
        public bool Holding => (Stage == HelperStage.Carrying || Stage == HelperStage.Rescuing) && Pose.Holding;

        /// <summary>True once the knight has been let go after the first carry and walks on its own.</summary>
        public bool KnightWalks => Stage == HelperStage.Watching;

        /// <summary>True once the rescue has let the knight go at the end of the way.</summary>
        public bool Rescued { get; private set; }

        /// <summary>False once the Helper has flown out of sight.</summary>
        public bool Visible => Stage == HelperStage.Carrying || Stage == HelperStage.Rescuing
            || ((Stage == HelperStage.Departing || Stage == HelperStage.Watching) && _elapsed < HelperFlight.DepartSeconds);

        public HelperPose Pose {
            get {
                if (Stage == HelperStage.Departing || Stage == HelperStage.Done || Stage == HelperStage.Watching) {
                    return HelperFlight.Departing(_departX, _departY, _elapsed) ?? new HelperPose { Phase = HelperPhase.Hover, HelperX = _departX, HelperY = _departY + HelperFlight.ArrivalHeight };
                }
                return Flight.At(_elapsed);
            }
        }

        public void Advance(float seconds) {
            _elapsed += seconds;
            switch (Stage) {
                case HelperStage.Carrying when Flight.Released(_elapsed):
                    // The knight is set down; the Helper leaves at once while the knight walks on.
                    FlyOff();
                    Stage = HelperStage.Watching;
                    break;
                case HelperStage.Rescuing when Flight.Released(_elapsed):
                    Rescued = true;
                    Depart();
                    break;
                case HelperStage.Departing when _elapsed >= HelperFlight.DepartSeconds:
                    Stage = HelperStage.Done;
                    break;
            }
        }

        /// <summary>
        /// The knight walking alone stopped getting anywhere: the Helper comes back down from above and carries it
        /// to the end of the way. A knight that gets stuck again is not carried a third time.
        /// </summary>
        public void KnightStuck(float knightX, float knightY) {
            if (Stage != HelperStage.Watching) return;
            Flight = new HelperFlight(knightX, knightY, EndX, EndY);
            _elapsed = 0f;
            Stage = HelperStage.Rescuing;
            Announce(HelperMessageKind.Carry);
        }

        /// <summary>The knight reached the end of the way on its own; the Helper is already gone.</summary>
        public void KnightArrived() {
            if (Stage == HelperStage.Watching) Stage = HelperStage.Done;
        }

        /// <summary>Ends the journey early, such as when the knight leaves the room or the wait is called off.</summary>
        public void Abandon() {
            if (Stage == HelperStage.Carrying || Stage == HelperStage.Rescuing) Depart();
            else if (Stage == HelperStage.Watching) Stage = HelperStage.Done;
        }

        private void Depart() {
            FlyOff();
            Stage = HelperStage.Departing;
        }

        private void FlyOff() {
            var pose = Pose;
            _departX = pose.HelperX;
            _departY = pose.HelperY;
            _elapsed = 0f;
            Announce(HelperMessageKind.Depart);
        }

        private void Announce(HelperMessageKind kind) {
            Announced = kind == HelperMessageKind.Carry
                ? new HelperMessage { Kind = kind, FromX = Flight.FromX, FromY = Flight.FromY, ToX = Flight.ToX, ToY = Flight.ToY, StartX = Flight.StartX, StartY = Flight.StartY }
                : new HelperMessage { Kind = kind, FromX = _departX, FromY = _departY };
        }
    }

    public enum HelperMessageKind : byte {
        /// <summary>A carry begins: the Helper flies from its start to the knight and takes it to the destination.</summary>
        Carry = 0,
        /// <summary>The Helper flies away from where it is.</summary>
        Depart = 1,
    }

    /// <summary>
    /// What other players need to draw a Helper's change on their own: the flight is fully determined by these
    /// points, so nothing is sent while it plays.
    /// </summary>
    public struct HelperMessage {
        public HelperMessageKind Kind;
        public float FromX, FromY, ToX, ToY, StartX, StartY;
    }
}
