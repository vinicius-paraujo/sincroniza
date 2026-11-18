using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// A short course played with the knight's buttons, written as commands separated by ';':
    /// "hold right 0.5" holds a direction for a while, "jump 0.3" holds jump for a while, "dash" taps dash,
    /// "wall left 2" holds a direction until the knight clings to a wall on that side, "climb 3" jumps off and back
    /// onto that wall three times, "cling 1.5" waits until the knight clings to a wall, "land 2" waits for the
    /// ground and "wait 0.2" holds only the direction.
    /// </summary>
    internal sealed class AbilityCourse
    {
        private static readonly FieldInfo TouchingLeft = Field("touchingWallL");
        private static readonly FieldInfo TouchingRight = Field("touchingWallR");

        private readonly Queue<string[]> _commands;
        private string[] _current;
        private float _elapsed;
        private int _climbsLeft;
        private bool _clinging;

        public AbilityCourse(string script)
        {
            _commands = new Queue<string[]>(script.Split(';').Select(part => part.Trim()).Where(part => part.Length > 0)
                .Select(part => part.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)));
        }

        /// <summary>Why the course could not go on, or null while it goes well.</summary>
        public string Failure { get; private set; }

        public bool Done => _current == null && _commands.Count == 0;

        /// <summary>Plays one frame of the course with the buttons; true once every command has run.</summary>
        public bool Tick(HeroController hero, VirtualButtons buttons)
        {
            if (_current == null)
            {
                if (_commands.Count == 0) return true;
                _current = _commands.Dequeue();
                _elapsed = 0f;
                _climbsLeft = _current[0] == "climb" ? Int(1) : 0;
                _clinging = true;
            }
            _elapsed += Time.deltaTime;
            if (Step(hero, buttons)) _current = null;
            buttons.Apply(hero);
            return Done;
        }

        // True when the current command is over.
        private bool Step(HeroController hero, VirtualButtons buttons)
        {
            switch (_current[0])
            {
                case "hold":
                    buttons.Direction = Side(1);
                    return _elapsed >= Number(2);
                case "wait":
                    return _elapsed >= Number(1);
                case "jump":
                    buttons.Jump = _elapsed < Number(1);
                    return !buttons.Jump;
                case "dash":
                    buttons.Dash = _elapsed < 0.1f;
                    return !buttons.Dash;
                case "land":
                    if (hero.cState.onGround) return true;
                    return Expire(Number(1), "the knight did not land");
                case "wall":
                    {
                        buttons.Direction = Side(1);
                        if (hero.cState.wallSliding || Touching(hero, buttons.Direction)) return true;
                        return Expire(Number(2), $"no wall reached on the {_current[1]}");
                    }
                case "climb":
                    return Climb(hero, buttons);
                case "cling":
                    if (hero.cState.wallSliding) return true;
                    return Expire(Number(1), "the knight did not cling to the wall");
                default:
                    Failure = $"unknown command {_current[0]}";
                    return true;
            }
        }

        // Each climb: let go of jump, cling again holding towards the wall, then jump off it.
        private bool Climb(HeroController hero, VirtualButtons buttons)
        {
            if (_clinging)
            {
                buttons.Jump = false;
                if (hero.cState.wallSliding)
                {
                    _clinging = false;
                    _elapsed = 0f;
                    return false;
                }
                return Expire(1.5f, $"the knight did not cling to the wall again ({_climbsLeft} climbs left)");
            }
            buttons.Jump = _elapsed < 0.25f;
            if (buttons.Jump) return false;
            _climbsLeft--;
            _clinging = true;
            _elapsed = 0f;
            return _climbsLeft <= 0;
        }

        private bool Expire(float limit, string failure)
        {
            if (_elapsed < limit) return false;
            Failure = failure;
            return true;
        }

        private static bool Touching(HeroController hero, float direction) =>
            direction < 0f ? (bool)TouchingLeft.GetValue(hero) : direction > 0f && (bool)TouchingRight.GetValue(hero);

        private float Side(int index) => _current[index] == "left" ? -1f : _current[index] == "right" ? 1f : 0f;
        private float Number(int index) => float.Parse(_current[index], CultureInfo.InvariantCulture);
        private int Int(int index) => int.Parse(_current[index], CultureInfo.InvariantCulture);

        private static FieldInfo Field(string name) =>
            typeof(HeroController).GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    }

    /// <summary>How many times each ability began, counted from the knight's state frame by frame.</summary>
    internal sealed class AbilityTally
    {
        private bool _jumping, _doubleJumping, _wallJumping, _dashing, _wallSliding;

        public int Jumps { get; private set; }
        public int DoubleJumps { get; private set; }
        public int WallJumps { get; private set; }
        public int Dashes { get; private set; }
        public int Clings { get; private set; }

        public void Sample(HeroController hero)
        {
            var state = hero.cState;
            // A jump begun on a wall, clinging or only touching it in the air, is the wall jump the game allows
            // there; the game's own wall jump state is not set by it.
            if (state.jumping && !_jumping && (_wallSliding || _onWall)) WallJumps++;
            else if (state.jumping && !_jumping) Jumps++;
            else if (state.wallJumping && !_wallJumping) WallJumps++;
            if (state.doubleJumping && !_doubleJumping) DoubleJumps++;
            if (state.dashing && !_dashing) Dashes++;
            if (state.wallSliding && !_wallSliding) Clings++;
            _jumping = state.jumping;
            _doubleJumping = state.doubleJumping;
            _wallJumping = state.wallJumping;
            _dashing = state.dashing;
            _wallSliding = state.wallSliding;
            _onWall = state.touchingWall && !state.onGround;
        }

        private bool _onWall;

        public override string ToString() =>
            $"{Jumps} jumps, {DoubleJumps} double jumps, {WallJumps} wall jumps, {Dashes} dashes, {Clings} clings";
    }
}
