using System;
using System.Linq;
using System.Reflection;
using HutongGames.PlayMaker;
using MonoMod.RuntimeDetour;
using Sincroniza.Core.Logging;
using UnityEngine;

namespace Sincroniza.Client.Bosses.Targeting;

/// <summary>
/// Lets the game's walking component react to every player in the room, and not only to the local knight.
/// </summary>
/// <remarks>
/// <see cref="Walker"/> reads the hero itself, outside any machine. It starts walking once the camera comes within
/// 60 units or, for an ambush, once the hero crosses a given x; and while it walks it turns round to face the hero
/// behind it when the hero is in its range and in sight. On the scene host that means the host's knight only: a
/// husk walked on with another player at its back. The same tests are made here for the other knights, with the
/// knight the enemy chases preferred when it turns.
/// </remarks>
public sealed class WalkerReach
{
    private const float CameraDistanceForActivation = 60f;
    private const float WaitHeroXThreshold = 1f;
    private const int TerrainMask = 256;
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static readonly FieldInfo DidFulfilCamera = typeof(Walker).GetField("didFulfilCameraDistanceCondition", Private);
    private static readonly FieldInfo DidFulfilHeroX = typeof(Walker).GetField("didFulfilHeroXCondition", Private);
    private static readonly FieldInfo WaitForHeroX = typeof(Walker).GetField("waitForHeroX", Private);
    private static readonly FieldInfo WaitHeroX = typeof(Walker).GetField("waitHeroX", Private);
    private static readonly FieldInfo TurnCooldown = typeof(Walker).GetField("turnCooldownRemaining", Private);
    private static readonly FieldInfo PreventTurning = typeof(Walker).GetField("preventTurningToFaceHero", Private);
    private static readonly FieldInfo CurrentFacing = typeof(Walker).GetField("currentFacing", Private);
    private static readonly FieldInfo Range = typeof(Walker).GetField("alertRange", Private);
    private static readonly FieldInfo Sight = typeof(Walker).GetField("lineOfSightDetector", Private);
    private static readonly MethodInfo BeginTurning = typeof(Walker).GetMethod("BeginTurning", Private);

    private readonly TargetPlayers _players;
    private readonly ILog _log;
    private Hook _waiting;
    private Hook _walking;

    public WalkerReach(TargetPlayers players, ILog log)
    {
        _players = players;
        _log = log;
    }

    public void Register()
    {
        try
        {
            _waiting = new Hook(typeof(Walker).GetMethod("UpdateWaitingForConditions", Private),
                (Action<Action<Walker>, Walker>)OnWaiting);
            _walking = new Hook(typeof(Walker).GetMethod("UpdateWalking", Private),
                (Action<Action<Walker>, Walker>)OnWalking);
        }
        catch (Exception e)
        {
            // A game whose walker differs keeps its own behaviour, for the host's knight only.
            _log.Error($"Walkers react to the scene host only: their hooks could not be installed: {e}");
        }
    }

    private void OnWaiting(Action<Walker> original, Walker walker)
    {
        try
        {
            Vector2 position = walker.transform.position;
            bool camera = (bool)DidFulfilCamera.GetValue(walker);
            // Another player's camera follows its knight, so the knight stands for it.
            if (!camera && _players.OtherKnights().Any(knight => ((Vector2)knight.transform.position - position).sqrMagnitude
                    < CameraDistanceForActivation * CameraDistanceForActivation))
            {
                DidFulfilCamera.SetValue(walker, true);
                camera = true;
            }
            if (camera && (bool)WaitForHeroX.GetValue(walker) && !(bool)DidFulfilHeroX.GetValue(walker))
            {
                float x = (float)WaitHeroX.GetValue(walker);
                if (_players.OtherKnights().Any(knight => Mathf.Abs(knight.transform.position.x - x) < WaitHeroXThreshold))
                {
                    DidFulfilHeroX.SetValue(walker, true);
                }
            }
        }
        catch (Exception e)
        {
            _log.Error($"Could not widen the start of {walker.name}: {e}");
        }

        original(walker);
    }

    private void OnWalking(Action<Walker> original, Walker walker)
    {
        try
        {
            if (TurnsToAnotherKnight(walker))
            {
                BeginTurning.Invoke(walker, new object[] { -(int)CurrentFacing.GetValue(walker) });
                return;
            }
        }
        catch (Exception e)
        {
            _log.Error($"Could not widen the turn of {walker.name}: {e}");
        }

        original(walker);
    }

    // The game's own test, made for the knight the enemy chases when it is another player's: behind the enemy, in its
    // range and with no terrain between them. The local knight is left to the game.
    private bool TurnsToAnotherKnight(Walker walker)
    {
        if ((float)TurnCooldown.GetValue(walker) > 0f || (bool)PreventTurning.GetValue(walker)) return false;
        var range = Range.GetValue(walker) as AlertRange;
        if (range == null || Sight.GetValue(walker) == null) return false;

        GameObject knight = ChasedKnight(walker);
        if (knight == null || HeroController.instance != null && knight == HeroController.instance.gameObject) return false;
        if (!_players.OtherKnights().Contains(knight)) return false;

        Vector2 from = walker.transform.position;
        Vector2 to = knight.transform.position;
        int facing = (int)CurrentFacing.GetValue(walker);
        if (to.x > from.x == facing > 0) return false;

        Collider2D body = knight.GetComponentInChildren<Collider2D>();
        if (body == null || !range.GetComponents<Collider2D>().Any(area => area.enabled && area.Distance(body).isOverlapped)) return false;
        Vector2 line = to - from;
        return !Physics2D.Raycast(from, line.normalized, line.magnitude, TerrainMask);
    }

    // The knight its machines chase, or the nearest player when none of them holds a target.
    private GameObject ChasedKnight(Walker walker)
    {
        foreach (PlayMakerFSM fsm in walker.GetComponents<PlayMakerFSM>())
        {
            GameObject target = fsm.FsmVariables.FindFsmGameObject(FsmTargetBinding.VariableName)?.Value;
            if (target != null) return target;
        }
        return _players.Nearest(walker.transform.position);
    }
}
