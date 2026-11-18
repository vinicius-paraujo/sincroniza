using System.Reflection;
using UnityEngine;

namespace Sincroniza.Client.Hero
{
    /// <summary>
    /// What the game does with left and right besides walking. A knight only clings to a wall while its player
    /// holds towards it, and a wall jump only lets go of its lock when the player steers; the game reads both from
    /// the buttons themselves, which nobody presses while the knight is walked. Without them a replayed climb never
    /// takes hold of the wall. The same checks and effects as the game's own reading are applied for the direction
    /// the walk holds.
    /// </summary>
    public static class HeroWall
    {
        private static readonly FieldInfo TouchingLeft = Field("touchingWallL");
        private static readonly FieldInfo TouchingRight = Field("touchingWallR");
        private static readonly FieldInfo SlidingLeft = Field("wallSlidingL");
        private static readonly FieldInfo SlidingRight = Field("wallSlidingR");
        private static readonly FieldInfo AirDashed = Field("airDashed");
        private static readonly FieldInfo DoubleJumped = Field("doubleJumped");
        private static readonly FieldInfo Locked = Field("wallLocked");
        private static readonly FieldInfo JumpedLeft = Field("wallJumpedL");
        private static readonly FieldInfo JumpedRight = Field("wallJumpedR");
        private static readonly FieldInfo LockSteps = Field("wallLockSteps");
        private static readonly FieldInfo ShortLock = Field("WJLOCK_STEPS_SHORT");
        private static readonly FieldInfo Dust = Field("wallslideDustPrefab");
        private static readonly MethodInfo CanSlide = Method("CanWallSlide");
        private static readonly MethodInfo CancelFall = Method("CancelFallEffects");
        private static readonly MethodInfo CancelSlide = Method("CancelWallsliding");

        /// <summary>Called each frame with the direction held: -1, 0 or 1.</summary>
        public static void Hold(HeroController hero, float direction)
        {
            var state = hero.cState;
            if (direction != 0f && !state.wallSliding && !state.attacking && PlayerData.instance.GetBool("hasWalljump")
                && (bool)CanSlide.Invoke(hero, null))
            {
                if (direction < 0f && Is(TouchingLeft, hero)) Cling(hero, left: true);
                else if (direction > 0f && Is(TouchingRight, hero)) Cling(hero, left: false);
            }

            // Holding away from the wall the knight slides on lets go of it.
            if (state.wallSliding && ((direction > 0f && Is(SlidingLeft, hero)) || (direction < 0f && Is(SlidingRight, hero))))
            {
                CancelSlide.Invoke(hero, null);
            }

            // After a wall jump the knight is pushed away for a while; steering on lets it go sooner, as it does
            // for a player who holds the stick.
            if (Is(Locked, hero) && (int)LockSteps.GetValue(hero) >= (int)ShortLock.GetValue(hero)
                && ((direction > 0f && Is(JumpedLeft, hero)) || (direction < 0f && Is(JumpedRight, hero))))
            {
                Locked.SetValue(hero, false);
            }
        }

        private static void Cling(HeroController hero, bool left)
        {
            AirDashed.SetValue(hero, false);
            DoubleJumped.SetValue(hero, false);
            hero.cState.wallSliding = true;
            hero.cState.willHardLand = false;
            // The dust is only the look of the slide; reached by name, as the game itself sets it.
            var dust = Dust.GetValue(hero);
            dust?.GetType().GetProperty("enableEmission")?.SetValue(dust, true, null);
            SlidingLeft.SetValue(hero, left);
            SlidingRight.SetValue(hero, !left);
            if (left) hero.FaceLeft(); else hero.FaceRight();
            CancelFall.Invoke(hero, null);
        }

        private static bool Is(FieldInfo field, HeroController hero) => (bool)field.GetValue(hero);

        private static FieldInfo Field(string name) =>
            typeof(HeroController).GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        private static MethodInfo Method(string name) =>
            typeof(HeroController).GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    }
}
