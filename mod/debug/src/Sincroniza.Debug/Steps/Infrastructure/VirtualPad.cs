using System;
using System.Reflection;
using MonoMod.RuntimeDetour;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// A scripted player: it steers the game's own movement, jumps over what blocks the way and swings the nail.
    /// Nothing is placed directly, so collisions and triggers behave as in play.
    /// </summary>
    internal sealed class VirtualPad : IDisposable
    {
        private readonly Func<HeroController, float> _direction;
        private readonly ObstacleHop _hop = new ObstacleHop();
        private Hook _move;

        /// <param name="direction">The horizontal input each frame: -1, 0 or 1.</param>
        public VirtualPad(Func<HeroController, float> direction)
        {
            _direction = direction;
            _move = new Hook(typeof(HeroController).GetMethod("Move", BindingFlags.Instance | BindingFlags.NonPublic),
                (Action<Action<HeroController, float>, HeroController, float>)((original, knight, input) =>
                    original(knight, _move == null ? input : _direction(knight))));
        }

        /// <summary>Called every frame while the pad is in use.</summary>
        public void Update(HeroController knight)
        {
            var direction = _direction(knight);
            // The run animation and the way the knight faces follow the input, as with a real stick.
            Sincroniza.Client.Hero.HeroLock.Steer(knight, direction);
            _hop.Update(knight, direction != 0f);
        }

        public void Attack(HeroController knight, float towards)
        {
            if (towards >= 0f) knight.FaceRight(); else knight.FaceLeft();
            knight.Attack(GlobalEnums.AttackDirection.normal);
        }

        /// <summary>Jumps with the game's own jump, held to full height.</summary>
        public void Jump(HeroController knight) => _hop.Jump(knight);

        public void Dispose()
        {
            _move?.Dispose();
            _move = null;
            _hop.Dispose();
        }
    }
}
