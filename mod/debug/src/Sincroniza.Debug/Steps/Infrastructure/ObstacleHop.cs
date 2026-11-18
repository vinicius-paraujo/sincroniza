using System;
using System.Reflection;
using MonoMod.RuntimeDetour;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Clears small obstacles during a scripted walk: when the knight stands still on the ground while it should be
    /// moving, it jumps with the game's own jump, held for a full jump. A path finder can replace this later; low
    /// steps and ledges are all the scripted rooms need today.
    /// </summary>
    internal sealed class ObstacleHop : IDisposable
    {
        private const float StuckSeconds = 0.3f;
        private const float StuckDistance = 0.05f;
        private const float HoldSeconds = 0.4f;

        private static readonly MethodInfo CanJump = Method("CanJump");
        private static readonly MethodInfo HeroJump = Method("HeroJump");

        // The game cuts a jump short when the button is not held; a scripted jump has no button.
        private readonly Hook _release = new Hook(Method("JumpReleased"),
            (Action<Action<HeroController>, HeroController>)((original, knight) =>
            {
                if (Time.unscaledTime > _holdUntil) original(knight);
            }));

        private static float _holdUntil;
        private float _lastX = float.NaN;
        private float _stillSince;

        /// <summary>Called every frame while the walk wants to move.</summary>
        public void Update(HeroController knight, bool moving)
        {
            var x = knight.transform.position.x;
            if (!moving || float.IsNaN(_lastX) || Mathf.Abs(x - _lastX) > StuckDistance)
            {
                _lastX = x;
                _stillSince = Time.unscaledTime;
                return;
            }
            if (Time.unscaledTime - _stillSince < StuckSeconds || !(bool)CanJump.Invoke(knight, null)) return;
            _holdUntil = Time.unscaledTime + HoldSeconds;
            HeroJump.Invoke(knight, null);
            _stillSince = Time.unscaledTime;
        }

        /// <summary>Starts a full jump when the game allows one.</summary>
        public void Jump(HeroController knight)
        {
            if (!(bool)CanJump.Invoke(knight, null)) return;
            _holdUntil = Time.unscaledTime + HoldSeconds;
            HeroJump.Invoke(knight, null);
        }

        public void Dispose()
        {
            _holdUntil = 0f;
            _release.Dispose();
        }

        private static MethodInfo Method(string name) =>
            typeof(HeroController).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    }
}
