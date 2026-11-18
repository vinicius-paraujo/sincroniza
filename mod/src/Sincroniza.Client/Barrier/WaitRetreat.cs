using System;
using System.Collections.Generic;
using System.Reflection;
using Sincroniza.Client.Helper;
using Sincroniza.Client.Hero;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Bosses.Retreat;
using Sincroniza.Core.Helper;
using UnityEngine;

namespace Sincroniza.Client.Barrier
{
    /// <summary>
    /// Walks a knight that gave up waiting out of the arena along the way a player recorded for it. The player has
    /// no control and enemies cannot hurt the knight on the way, so giving up never doubles as a way past the fight
    /// or into another event. Spikes and other hazards still work: an invincible knight that falls among them is
    /// never sent back to safe ground, and would stay there.
    /// </summary>
    public sealed class WaitRetreat
    {
        // A knight stopped by something nobody recorded must not stay without control.
        private const float TimeLimit = 20f;

        // A knight that gets no further along the way for this long, such as one caught where the recording no
        // longer fits, is given back to the player instead of walked against the obstacle.
        private const float StallLimit = 4f;
        private float _stalled;
        private int _lastIndex;

        private static readonly MethodInfo CanJump = Method("CanJump");
        private static readonly MethodInfo HeroJump = Method("HeroJump");
        private static readonly MethodInfo JumpReleased = Method("JumpReleased");
        private static readonly MethodInfo CanDash = Method("CanDash");
        private static readonly MethodInfo HeroDash = Method("HeroDash");
        private static readonly MethodInfo CanDoubleJump = Method("CanDoubleJump");
        private static readonly MethodInfo DoDoubleJump = Method("DoDoubleJump");
        private static readonly MethodInfo CanWallJump = Method("CanWallJump");
        private static readonly MethodInfo DoWallJump = Method("DoWallJump");

        private IList<RetreatPoint> _path;
        private int _index;
        private Func<Vector2, bool> _inside;

        // How far past the gates a knight is taken when the recording stops on their line, so it does not
        // count as waiting again the moment it is given back.
        private const float Beyond = 1.5f;
        private float _elapsed;

        // How long a knight is given at a point for the game to allow what was recorded there; past it, the knight
        // does what it can and goes on, so a refused ability never stops the walk.
        private const float ClingLimit = 0.5f;

        // How far from a point an ability recorded there is used once the game allows it.
        private const float AbilityReach = 1.5f;
        private float _clinging;

        // When the jump under way is let go, in seconds of the walk; negative while none is pending.
        private float _releaseAt = -1f;

        public bool Active => _path != null || _crossing != null;

        private string _scene;

        // Where a way out that goes on through a door ends, in the next room's own coordinates; null when it ends here.
        private RetreatPoint _beyond;

        // A knight the Helper had to fetch is carried as far as the door; once through it, the Helper sets it down
        // where the way out ends in the next room. Pending from the rescue until then.
        private RetreatPoint _crossing;
        private float _crossingWaited;
        private HelperJourney _arrival;

        // A knight that never reaches the next room, such as one stopped by a closed door, is not waited for.
        private const float CrossingLimit = 10f;

        // The Helper carries the knight to the way's end at once, wherever the knight is: in the air, on another
        // floor or behind a wall. A knight that still gets stuck from there is carried once more.
        private HelperJourney _helper;
        private int _closest;
        private bool _carried;

        /// <summary>False when the fight has neither a recorded path nor an entrance in this room.</summary>
        public bool Begin(WaitGateSettings gate, Func<Vector2, bool> inside) => Begin(gate, inside, Entered(gate));

        // An arena reached from both sides is left the way the knight came: the door it entered the room through
        // stands to one side of the gates.
        // An arena whose one entrance forks is left by the way of the half of the room the knight is in.
        private static RetreatSide Entered(WaitGateSettings gate)
        {
            if (!gate.TwoSided) return RetreatSide.Single;
            if (gate.Fork)
            {
                var hero = HeroController.instance;
                if (hero == null || GameManager.instance == null) return RetreatSide.Single;
                return RetreatSides.Entered(hero.transform.position.x, GameManager.instance.sceneWidth / 2f);
            }
            var name = GameManager.instance == null ? null : GameManager.instance.entryGateName;
            var door = string.IsNullOrEmpty(name) ? null : GameObject.Find(name);
            var span = WaitGate.Span(gate);
            if (door == null || span == null) return RetreatSide.Single;
            return RetreatSides.Entered(door.transform.position.x, span.Value.center.x);
        }

        public bool Begin(WaitGateSettings gate, Func<Vector2, bool> inside, RetreatSide entered)
        {
            var hero = HeroController.instance;
            if (Active || hero == null) return false;
            var whole = (IList<RetreatPoint>)gate.PathFor(entered) ?? Straight(gate, hero);
            var path = whole;
            if (path != null && GameManager.instance != null)
                path = RetreatPath.InRoom(path, GameManager.instance.sceneWidth, GameManager.instance.sceneHeight);
            if (path == null || path.Count == 0) return false;
            _beyond = whole.Count > path.Count ? whole[whole.Count - 1] : null;
            CancelCrossing();
            _scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            _path = path;
            _inside = inside;
            // Joined once the knight is on the ground, where the floor it stands on is known.
            _index = -1;
            _elapsed = 0f;
            _clinging = 0f;
            _releaseAt = -1f;
            _stalled = 0f;
            _lastIndex = -1;
            // The knight must keep accepting input to move at all; the lock takes the player's actions instead.
            hero.AcceptInput();
            HeroLock.Lock();
            var at = hero.transform.position;
            // Carried straight to where the way ends: set down partway, a knight can catch on what the recording
            // passes by and need a second carry.
            _closest = path.Count - 1;
            var end = path[path.Count - 1];
            _helper = new HelperJourney(at.x, at.y, end.X, end.Y, end.X, end.Y);
            _carried = true;
            HelperDirector.Begin(_helper);
            return true;
        }

        /// <summary>Called every frame; true on the frame the knight is given back to the player.</summary>
        public bool Tick()
        {
            var hero = HeroController.instance;
            if (_path == null) return _crossing != null && Cross(hero);
            _elapsed += Time.unscaledDeltaTime;
            // Through the door the way leads out of, the knight has left the arena: that is where the walk ends.
            if (hero == null || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != _scene) return Done();
            if (Carry(hero, out var gaveBack)) return gaveBack;
            if (_elapsed >= TimeLimit) return Stuck(hero);
            // Sent back to safe ground by a hazard, the knight rejoins the way from where it stands again.
            if (hero.cState.hazardRespawning)
            {
                _index = -1;
                _stalled = 0f;
                return false;
            }
            if (_index != _lastIndex)
            {
                _lastIndex = _index;
                _stalled = 0f;
            }
            else if ((_stalled += Time.unscaledDeltaTime) >= StallLimit)
            {
                return Stuck(hero);
            }

            var position = hero.transform.position;
            // A jump is let go as long after it began as the player held it.
            if (_releaseAt >= 0f && _elapsed >= _releaseAt)
            {
                _releaseAt = -1f;
                // Let go even after the jumping state ended: the knight keeps rising while the button is down.
                JumpReleased.Invoke(hero, null);
            }
            if (_index < 0)
            {
                if (!hero.cState.onGround) return false;
                _index = RetreatPath.Start(_path, position.x, position.y);
                if (_index < 0) return Done();
            }

            if (hero.cState.onGround && RetreatPath.Landed(_path, _index, position.y) is int landed && landed > 0)
            {
                // Already up where the player only got later: what was left of the way there is not needed.
                _index = landed;
                _clinging = 0f;
            }
            if (!hero.cState.onGround) KeepOnTheWay(hero, ref position);
            var point = _path[_index];
            var offWall = point.Dash && point.FromWall;
            // Aimed ahead, so the walk never comes to a stop at each point it passes: a single frame without
            // direction drops the run animation back to idle and the knight seems to stutter. A dash off a wall
            // is the exception: the knight holds towards the wall, the way it clings to it, until it dashes.
            HeroWalk.Towards(offWall
                ? position.x + (point.FacingRight ? -1f : 1f)
                : RetreatPath.Target(_path, _index, position.x, hero.cState.onGround, HeroWalk.Tolerance));
            var ready = Ready(hero, point);
            // A knight sliding down a wall can pass beneath the point a wall jump was recorded at without ever
            // reaching it; an ability it can use now is used within a wider reach.
            var near = (point.WallJump || offWall) && ready && Mathf.Abs(position.x - point.X) <= AbilityReach && Mathf.Abs(position.y - point.Y) <= AbilityReach;
            var passed = point.Jump && hero.cState.onGround
                ? RetreatPath.TookOff(_path, _index, position.x)
                : RetreatPath.Passed(_path, _index, position.x, position.y);
            if (!near && !passed) return false;
            // The game refuses an ability for a few frames at a time, such as a jump just before landing or a wall
            // jump before the knight clings; waiting for it keeps the climb that a single refusal would end.
            if (!ready && _clinging < ClingLimit)
            {
                _clinging += Time.unscaledDeltaTime;
                return false;
            }
            _clinging = 0f;
            Act(hero, point);
            if (_index < _path.Count - 1)
            {
                _index++;
                // A dash or a fall covers more points in a frame than a dense recording spaces; taking them one
                // per frame would leave the replay behind the knight and its next jump late. Points where the
                // player acted are still reached one by one.
                while (_index < _path.Count - 1 && !_path[_index].Acts && RetreatPath.Passed(_path, _index, position.x, position.y)) _index++;
                return false;
            }
            if (_inside(position))
            {
                var previous = _path[Mathf.Max(0, _index - 1)];
                var away = Mathf.Sign(point.X - previous.X);
                if (away == 0f) away = 1f;
                HeroWalk.Towards(position.x + away * Beyond);
                return false;
            }
            if (!hero.cState.onGround) return false;
            _helper?.KnightArrived();
            return Done();
        }

        // While the Helper holds the knight, the knight goes only where it is carried; once let go, it starts on
        // the point it was set down on. True when this frame is spent on the carry; gaveBack then says whether the
        // knight was given back to the player, after a rescue.
        private bool Carry(HeroController hero, out bool gaveBack)
        {
            gaveBack = false;
            if (_helper == null) return false;
            if (!HelperDirector.Plays) _helper.Advance(Time.deltaTime);
            var carrying = _helper.Stage == HelperStage.Carrying || _helper.Stage == HelperStage.Rescuing;
            if (carrying)
            {
                var pose = _helper.Pose;
                hero.AffectedByGravity(false);
                var body = hero.GetComponent<Rigidbody2D>();
                if (body != null) body.velocity = Vector2.zero;
                hero.transform.position = new Vector3(pose.KnightX, pose.KnightY, hero.transform.position.z);
                _stalled = 0f;
                _carried = true;
                return true;
            }
            if (!_carried) return false;
            _carried = false;
            hero.AffectedByGravity(true);
            if (_helper.Rescued)
            {
                // Carried to the door, the knight goes through it; the rest of the way is the Helper's in the next room.
                if (_beyond != null)
                {
                    _crossing = _beyond;
                    _crossingWaited = 0f;
                }
                gaveBack = Done();
                return true;
            }
            _index = Math.Max(0, _closest);
            _lastIndex = _index;
            _stalled = 0f;
            return false;
        }

        // A knight that gets nowhere on its own is carried once more, to the way's end; one that got stuck after
        // that is given back where it is.
        private bool Stuck(HeroController hero)
        {
            if (_helper == null || _helper.Rescued || _helper.Stage != HelperStage.Watching) return Done();
            HeroWalk.Stop();
            var at = hero.transform.position;
            _helper.KnightStuck(at.x, at.y);
            _stalled = 0f;
            _elapsed = 0f;
            return false;
        }

        // The game's physics carry a knight in the air while it stays near the recorded way; one that strays, such
        // as a jump short of the platform the player reached, is put back on it, and a fall that the way does not
        // make is stopped, or gravity would take it straight back off.
        private void KeepOnTheWay(HeroController hero, ref Vector3 position)
        {
            var kept = RetreatPath.Kept(_path, _index, position.x, position.y);
            if (kept.X == position.x && kept.Y == position.y) return;
            var body = hero.GetComponent<Rigidbody2D>();
            if (body != null && kept.Y > position.y && body.velocity.y < 0f) body.velocity = new Vector2(body.velocity.x, 0f);
            position = new Vector3(kept.X, kept.Y, position.z);
            hero.transform.position = position;
        }

        // The abilities the player used at this point, through the game's own checks, so a replay never does
        // what the knight could not, such as a second double jump.
        private void Act(HeroController hero, RetreatPoint point)
        {
            var jumped = false;
            if (point.WallJump && Can(CanWallJump, hero))
            {
                DoWallJump.Invoke(hero, null);
                jumped = true;
            }
            else if (point.Jump && Can(CanJump, hero))
            {
                HeroJump.Invoke(hero, null);
                jumped = true;
            }
            if (jumped && point.Hold is float hold) _releaseAt = _elapsed + hold;
            // Buttons are not read during the walk, so a jump only ends early where the player let it go; a jump
            // whose hold was recorded is let go by time instead.
            if (point.Release && _releaseAt < 0f && hero.cState.jumping) JumpReleased.Invoke(hero, null);
            if (point.DoubleJump && Can(CanDoubleJump, hero))
            {
                DoDoubleJump.Invoke(hero, null);
                jumped = true;
            }
            if (jumped && point.Hold is float held) _releaseAt = _elapsed + held;
            if (point.Dash && Can(CanDash, hero))
            {
                // With no direction held, the game dashes the way the knight faces, except from a wall, where it
                // turns the knight round first: there it must face the wall to dash the way the player did.
                var right = hero.cState.wallSliding ? !point.FacingRight : point.FacingRight;
                if (right) hero.FaceRight(); else hero.FaceLeft();
                HeroDash.Invoke(hero, null);
            }
        }

        private static bool Can(MethodInfo check, HeroController hero) => (bool)check.Invoke(hero, null);

        // Whether every ability recorded at this point is one the game allows the knight now; a dash recorded off
        // a wall also needs the knight on the wall, or it would go the other way.
        // A wall jump also starts the jumping state, so a point can hold both; either one taken is enough.
        private static bool Ready(HeroController hero, RetreatPoint point) =>
            (!point.WallJump || Can(CanWallJump, hero))
            && (!point.Jump || point.WallJump || Can(CanJump, hero))
            && (!point.DoubleJump || Can(CanDoubleJump, hero))
            && (!point.Dash || (Can(CanDash, hero) && (!point.FromWall || hero.cState.wallSliding)));

        // In the next room, once the knight is in control again: the Helper comes in, carries it to where the way
        // out ends and flies off, and the knight is given back there.
        private bool Cross(HeroController hero)
        {
            _crossingWaited += Time.unscaledDeltaTime;
            var here = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (_arrival == null)
            {
                if (_crossingWaited > CrossingLimit)
                {
                    CancelCrossing();
                    return true;
                }
                if (hero == null || here == _scene || GameManager.instance == null || GameManager.instance.IsInSceneTransition
                    || !hero.acceptingInput) return false;
                hero.AcceptInput();
                HeroLock.Lock();
                var at = hero.transform.position;
                _arrival = new HelperJourney(at.x, at.y, _crossing.X, _crossing.Y, _crossing.X, _crossing.Y);
                HelperDirector.Begin(_arrival);
                return false;
            }
            if (hero == null)
            {
                CancelCrossing();
                return true;
            }
            if (!HelperDirector.Plays) _arrival.Advance(Time.deltaTime);
            if (_arrival.Stage == HelperStage.Carrying)
            {
                var pose = _arrival.Pose;
                hero.AffectedByGravity(false);
                var body = hero.GetComponent<Rigidbody2D>();
                if (body != null) body.velocity = Vector2.zero;
                hero.transform.position = new Vector3(pose.KnightX, pose.KnightY, hero.transform.position.z);
                return false;
            }
            // Set down, the knight is the player's again while the Helper is still seen flying off.
            if (HeroLock.Locked)
            {
                hero.AffectedByGravity(true);
                HeroLock.Unlock();
                _crossingWaited = 0f;
            }
            if (_crossingWaited < HelperFlight.DepartSeconds) return false;
            _arrival.KnightArrived();
            _arrival = null;
            _crossing = null;
            return true;
        }

        /// <summary>Drops a crossing still pending, such as when the session ends.</summary>
        public void CancelCrossing()
        {
            if (_arrival != null)
            {
                _arrival.Abandon();
                var hero = HeroController.instance;
                if (hero != null) hero.AffectedByGravity(true);
                HeroLock.Unlock();
            }
            _arrival = null;
            _crossing = null;
        }

        public void Finish()
        {
            if (_path == null) return;
            _path = null;
            HeroWalk.Stop();
            HeroLock.Unlock();
            var hero = HeroController.instance;
            if (hero != null && _carried) hero.AffectedByGravity(true);
            _carried = false;
            _helper?.Abandon();
            _helper = null;
        }

        private bool Done()
        {
            Finish();
            return true;
        }

        // The entrance less a margin towards the knight, for fights nobody has recorded yet.
        private static IList<RetreatPoint> Straight(WaitGateSettings gate, HeroController hero)
        {
            var door = string.IsNullOrEmpty(gate.Exit) ? null : GameObject.Find(gate.Exit);
            if (door == null) return null;
            var x = door.transform.position.x + gate.Margin * Mathf.Sign(hero.transform.position.x - door.transform.position.x);
            return new List<RetreatPoint> { new RetreatPoint { X = x, Y = door.transform.position.y, Grounded = true } };
        }

        private static MethodInfo Method(string name) =>
            typeof(HeroController).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    }
}
