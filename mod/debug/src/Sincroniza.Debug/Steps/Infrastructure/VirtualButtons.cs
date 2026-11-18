using System;
using System.Reflection;
using MonoMod.RuntimeDetour;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Plays the knight's buttons as a player would. The game's button reads are too small to be hooked, so a press
    /// does what the game's queue of inputs does with a real one: a jump is a wall jump on a wall, a jump on the
    /// ground and a double jump in the air, each only when the game allows it, and a dash goes the way the stick is
    /// held. While jump is held, the game's check that cuts a jump short when the button is up is kept from running.
    /// </summary>
    internal sealed class VirtualButtons : IDisposable
    {
        private static readonly FieldInfo MoveInput = Field("move_input");
        private static readonly MethodInfo CanJump = Method("CanJump"), HeroJump = Method("HeroJump");
        private static readonly MethodInfo CanWallJump = Method("CanWallJump"), DoWallJump = Method("DoWallJump");
        private static readonly MethodInfo CanDoubleJump = Method("CanDoubleJump"), DoDoubleJump = Method("DoDoubleJump");
        private static readonly MethodInfo CanDash = Method("CanDash"), HeroDash = Method("HeroDash");
        private static readonly MethodInfo JumpReleased = Method("JumpReleased");

        private readonly Hook _look, _release;
        private bool _jump, _dash, _pressedJump, _releasedJump, _pressedDash;

        /// <summary>-1, 0 or 1: the stick held left or right.</summary>
        public float Direction { get; set; }

        public bool Jump
        {
            get => _jump;
            set
            {
                if (value && !_jump) _pressedJump = true;
                if (!value && _jump) _releasedJump = true;
                _jump = value;
            }
        }

        public bool Dash
        {
            get => _dash;
            set
            {
                if (value && !_dash) _pressedDash = true;
                _dash = value;
            }
        }

        public VirtualButtons()
        {
            // The stick is read once per frame into the knight's input; it is set after that read, together with
            // the wall cling the game would start for a stick held towards a wall.
            _look = new Hook(Method("LookForInput"), (Action<Action<HeroController>, HeroController>)((original, hero) =>
            {
                original(hero);
                MoveInput.SetValue(hero, Direction);
                Sincroniza.Client.Hero.HeroWall.Hold(hero, Direction);
            }));
            _release = new Hook(JumpReleased, (Action<Action<HeroController>, HeroController>)((original, hero) =>
            {
                if (!_jump) original(hero);
            }));
        }

        /// <summary>Called once per frame after the buttons were set for it.</summary>
        public void Apply(HeroController hero)
        {
            if (_pressedJump)
            {
                _pressedJump = false;
                if (Can(CanWallJump, hero)) DoWallJump.Invoke(hero, null);
                else if (Can(CanJump, hero)) HeroJump.Invoke(hero, null);
                else if (Can(CanDoubleJump, hero)) DoDoubleJump.Invoke(hero, null);
            }
            if (_releasedJump)
            {
                _releasedJump = false;
                JumpReleased.Invoke(hero, null);
            }
            if (_pressedDash)
            {
                _pressedDash = false;
                if (Can(CanDash, hero))
                {
                    // A dash goes where the stick points, except off a wall, where the game turns the knight round.
                    if (!hero.cState.wallSliding && Direction > 0f) hero.FaceRight();
                    else if (!hero.cState.wallSliding && Direction < 0f) hero.FaceLeft();
                    HeroDash.Invoke(hero, null);
                }
            }
        }

        private static bool Can(MethodInfo check, HeroController hero) => (bool)check.Invoke(hero, null);

        public void Dispose()
        {
            _look.Dispose();
            _release.Dispose();
        }

        private static FieldInfo Field(string name) =>
            typeof(HeroController).GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private static MethodInfo Method(string name) =>
            typeof(HeroController).GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    }
}
