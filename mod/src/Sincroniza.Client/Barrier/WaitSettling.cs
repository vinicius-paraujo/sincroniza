using System;
using Sincroniza.Client.Hero;
using Sincroniza.Core.Barrier;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Logging;
using UnityEngine;

namespace Sincroniza.Client.Barrier
{
    /// <summary>
    /// Brings a knight that has just started waiting to where it waits and reports it only once settled, so the first
    /// report is a grounded, still point for everyone.
    /// </summary>
    internal sealed class WaitSettling
    {
        // A knight that cannot reach the point, such as one blocked by a wall, still waits where it stopped.
        private const float WalkLimit = 4f;
        // Far enough from the sides of the area for the knight's body and the gate's half to stay apart.
        private const float ClearOfGate = 1.2f;

        private readonly Func<string> _waitingAt;
        private readonly Func<string, Vector2?> _sharedPoint;
        private readonly Func<string, WaitGateSettings> _gateOf;
        private readonly Func<string, Vector2, bool> _arrived;
        private readonly HeroFreeze _freeze;
        private readonly WaitGate _gate;
        private readonly ILog _log;
        private readonly Action<string, Vector2> _settled;
        private readonly Action<string> _rejected;
        private float _elapsed;
        private bool _inward;

        public WaitSettling(Func<string> waitingAt, Func<string, Vector2?> sharedPoint, Func<string, WaitGateSettings> gateOf,
            Func<string, Vector2, bool> arrived, HeroFreeze freeze, WaitGate gate, ILog log,
            Action<string, Vector2> settled, Action<string> rejected)
        {
            _waitingAt = waitingAt;
            _sharedPoint = sharedPoint;
            _gateOf = gateOf;
            _arrived = arrived;
            _freeze = freeze;
            _gate = gate;
            _log = log;
            _settled = settled;
            _rejected = rejected;
        }

        /// <summary>The fight whose wait is still being settled, if any.</summary>
        public string Fight { get; private set; }

        public void Begin(string fightId)
        {
            Fight = fightId;
            _elapsed = 0f;
        }

        public void Cancel() => Fight = null;

        public void Tick(HeroController hero)
        {
            if (Fight == null) return;
            if (_waitingAt() != Fight) { Fight = null; HeroWalk.Stop(); EndInward(); return; }
            var elapsed = _elapsed;
            _elapsed += Time.unscaledDeltaTime;
            // The area around the waiting knight can reach past a battle gate. Whoever arrives walks to the waiting
            // knight first, so the gates never close between them.
            // Behind gates the area itself is the meeting place, so nobody walks to the waiting knight.
            if (!Gated(Fight) && _sharedPoint(Fight) is Vector2 shared && elapsed < WalkLimit
                && Math.Abs(hero.transform.position.x - shared.x) > HeroWalk.Tolerance)
            {
                HeroWalk.Towards(shared.x);
                if (Math.Abs(hero.transform.position.x - shared.x) > HeroWalk.Tolerance) return;
            }
            // A fight can begin while the knight is still outside the gates, such as on a ledge beside them. It is
            // walked inwards, never out, and the gates turn solid only once it is inside.
            // Once walking in, it goes on until its whole body is past the gate it crossed: stopped as soon as its
            // middle counts as inside, half of it would stand in the gate as it turns solid.
            if (Gated(Fight) && elapsed < WalkLimit && WaitGate.Area(_gateOf(Fight)) is Rect span
                && (!_arrived(Fight, hero.transform.position) || (_inward && !Clear(span, hero.transform.position.x))))
            {
                if (!_inward) _log.Info($"Fight {Fight}: the knight starts outside the gates at {(Vector2)hero.transform.position}; walking it in towards x {span.center.x:F1}.");
                _inward = true;
                // Where the walk in takes the knight, twice a second, so a walk that never ends can be followed.
                if ((int)(elapsed * 2f) != (int)(_elapsed * 2f)) _log.Info($"Fight {Fight}: walking in at {(Vector2)hero.transform.position}, grounded {hero.cState.onGround}, area from x {span.x:F2}, width {span.width:F2}, from y {span.y:F2}, height {span.height:F2}.");
                _freeze.Steer();
                HeroWalk.Towards(span.center.x);
                return;
            }
            if (_inward) _log.Info($"Fight {Fight}: walked in {(_arrived(Fight, hero.transform.position) ? "to" : "towards")} {(Vector2)hero.transform.position} after {elapsed:F2} s.");
            EndInward();
            HeroWalk.Stop();
            _freeze.Hold();
            if (!SettleRule.IsSettled(hero.cState.onGround, GroundProbe.Beneath(hero.transform.position), hero.cState.dashing, hero.cState.attacking,
                    hero.cState.recoiling, elapsed)) return;
            var fightId = Fight;
            Fight = null;
            _log.Info($"Fight {fightId}: settled after {elapsed:F2} s, grounded {hero.cState.onGround}.");
            var point = (Vector2)hero.transform.position;
            if (!_arrived(fightId, point)) { _rejected(fightId); return; }
            _settled(fightId, point);
        }

        private bool Gated(string fightId) => _gateOf(fightId) != null;

        private void EndInward()
        {
            if (!_inward) return;
            _inward = false;
            HeroWalk.Stop();
            HeroLock.Unlock();
            if (Fight != null && Gated(Fight)) _gate.Solid(true);
        }

        private static bool Clear(Rect span, float x) => x >= span.x + ClearOfGate && x <= span.x + span.width - ClearOfGate;
    }
}
