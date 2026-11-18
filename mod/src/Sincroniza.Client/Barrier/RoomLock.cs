using System;
using HutongGames.PlayMaker;
using UnityEngine.SceneManagement;

namespace Sincroniza.Client.Barrier
{
    /// <summary>An object that ignores one event until a moment of its fight has come once.</summary>
    internal sealed class RoomLock
    {
        private readonly Fsm _locked;
        private readonly string _event;
        private readonly Func<bool> _opens;
        private bool _open;

        public RoomLock(Scene scene, Fsm locked, string evt, Func<bool> opens)
        {
            Scene = scene;
            _locked = locked;
            _event = evt;
            _opens = opens;
        }

        public Scene Scene { get; }

        // Once open the lock stays open, even if the fight moves on to another state afterwards. Only the one
        // event is dropped: the object's own setup events must still run, or a prize already taken would not
        // remove itself when the room loads.
        public bool Holds(Fsm fsm, string evt)
        {
            if (_open || fsm != _locked || evt != _event) return false;
            _open = _opens();
            return !_open;
        }
    }
}
