namespace Sincroniza.Client.Hero
{
    /// <summary>
    /// Takes every action away from the player while the knight still moves. The game only walks a knight that
    /// accepts input, so the walk back cannot simply ignore input; instead the buttons are not read, and every
    /// ability the game's own state machines ask about is refused.
    /// </summary>
    public static class HeroLock
    {
        private static bool _installed;

        public static bool Locked { get; private set; }

        public static void Lock()
        {
            Install();
            Locked = true;
        }

        public static void Unlock() => Locked = false;

        private static readonly System.Reflection.FieldInfo MoveInput =
            typeof(HeroController).GetField("move_input", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);

        // In place of the buttons, the walk's own direction: the game picks the running animation from it and
        // turns the knight towards it, so the knight runs forwards instead of sliding with its back turned.
        private static void Steer(HeroController hero) => Steer(hero, HeroWalk.Direction(hero));

        /// <summary>Moves the knight as if the stick pointed this way: running animation and facing included.</summary>
        public static void Steer(HeroController hero, float direction)
        {
            MoveInput.SetValue(hero, direction);
            HeroWall.Hold(hero, direction);
            var state = hero.cState;
            if (direction == 0f || state.dashing || state.wallSliding || state.wallJumping || state.recoiling) return;
            if (direction > 0f && !state.facingRight) hero.FaceRight();
            else if (direction < 0f && state.facingRight) hero.FaceLeft();
        }

        private static void Install()
        {
            if (_installed) return;
            _installed = true;
            On.HeroController.LookForInput += (original, hero) =>
            {
                if (!Locked) original(hero);
                else Steer(hero);
            };
            On.HeroController.LookForQueueInput += (original, hero) => { if (!Locked) original(hero); };
            On.HeroController.CanCast += (original, hero) => !Locked && original(hero);
            On.HeroController.CanFocus += (original, hero) => !Locked && original(hero);
            On.HeroController.CanNailArt += (original, hero) => !Locked && original(hero);
            On.HeroController.CanQuickMap += (original, hero) => !Locked && original(hero);
            On.HeroController.CanSuperDash += (original, hero) => !Locked && original(hero);
            On.HeroController.CanDreamNail += (original, hero) => !Locked && original(hero);
            On.HeroController.CanDreamGate += (original, hero) => !Locked && original(hero);
            On.HeroController.CanInteract += (original, hero) => !Locked && original(hero);
            On.HeroController.CanOpenInventory += (original, hero) => !Locked && original(hero);
            On.HeroController.CanInspect += (original, hero) => !Locked && original(hero);
            On.HeroController.CanTalk += (original, hero) => !Locked && original(hero);
            On.HeroController.CanBackDash += (original, hero) => !Locked && original(hero);
        }
    }
}
