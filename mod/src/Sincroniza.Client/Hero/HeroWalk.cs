using System;
using System.Reflection;
using MonoMod.RuntimeDetour;
using UnityEngine;

namespace Sincroniza.Client.Hero;

/// <summary>
/// Walks the knight with the game's own horizontal movement towards a point, overriding the player's input.
/// The knight crosses the room as if the player walked it, so triggers and collisions behave as in play.
/// </summary>
public static class HeroWalk
{
    private static Hook s_move;
    private static float? s_target;

    /// <summary>Close enough to stand beside the waiting knight.</summary>
    public const float Tolerance = 0.4f;

    public static void Towards(float x)
    {
        s_move = s_move ?? new Hook(typeof(HeroController).GetMethod("Move", BindingFlags.Instance | BindingFlags.NonPublic),
            (Action<Action<HeroController, float>, HeroController, float>)Move);
        s_target = x;
    }

    public static void Stop() => s_target = null;

    /// <summary>-1, 0 or 1: the way the walk takes the knight on this frame.</summary>
    public static float Direction(HeroController hero)
    {
        if (!(s_target is float target)) return 0f;
        float distance = target - hero.transform.position.x;
        return Mathf.Abs(distance) <= Tolerance ? 0f : Mathf.Sign(distance);
    }

    private static void Move(Action<HeroController, float> original, HeroController hero, float direction)
    {
        if (s_target != null) direction = Direction(hero);
        original(hero, direction);
    }
}
