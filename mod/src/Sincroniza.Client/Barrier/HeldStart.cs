using HutongGames.PlayMaker;
using Sincroniza.Client.StateMachines;
using Sincroniza.Core.Bosses;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sincroniza.Client.Barrier
{
    /// <summary>
    /// A held start and the object whose area marks it.
    /// </summary>
    public sealed class HeldStart
    {
        // How far the knight must move from a start without its own area before it counts as away.
        private const float AwayDistance = 4f;

        private readonly GameObject _marker;

        public HeldStart(string fightId, FsmHold hold, PlayMakerFSM fsm, FightStart start)
        {
            FightId = fightId;
            Hold = hold;
            _marker = fsm.gameObject;
            Scene = _marker.scene;
            Machine = fsm.Fsm;
            FromState = start.FromState;
            Event = start.Event;
            CountsArrival = start.CountsArrival;
            Sensor = start.Sensor;
            if (Sensor != null) _area = new StartArea(Sensor, _marker.name);
        }

        public string FightId { get; }
        public FsmHold Hold { get; }
        public Scene Scene { get; }
        public Fsm Machine { get; }
        public string FromState { get; }
        public string Event { get; }
        public bool CountsArrival { get; }
        public string Sensor { get; }

        private readonly StartArea _area;

        /// <summary>Whether this player's own knight stands in the start's area.</summary>
        public bool Holds(Collider2D knight) => _area != null && _area.Holds(knight);

        public bool NativeRunning => _marker != null && _marker.activeInHierarchy
            && Machine.Owner is PlayMakerFSM owner && owner.enabled;

        public bool AtSource => _marker != null && Machine.ActiveStateName == FromState;

        /// <summary>
        /// Whether a knight standing in the start's area still sets it off: the machine waits at the start, or is held
        /// there; or the original is switched off because HKMP runs the boss on the scene host. A machine stopped
        /// on a live object, or one already past its start, begins nothing.
        /// </summary>
        public bool Armed => _marker != null && (!_marker.activeInHierarchy
            || (Machine.Owner is PlayMakerFSM owner && owner.enabled && (AtSource || Hold.IsHeld)));

        public bool MatchesObject(string name) => _marker != null
            && (_marker.name == name || _marker.name == name + "(Clone)");

        public bool IsAway(Vector2 knight)
        {
            if (_marker == null)
            {
                return true;
            }

            var area = _marker.GetComponent<Collider2D>();
            return area != null
                ? !area.OverlapPoint(knight)
                : Vector2.Distance(knight, _marker.transform.position) > AwayDistance;
        }
    }
}
