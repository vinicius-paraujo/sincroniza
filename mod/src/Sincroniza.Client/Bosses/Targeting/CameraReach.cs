using System;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using MonoMod.RuntimeDetour;
using Sincroniza.Core.Logging;
using UnityEngine;

namespace Sincroniza.Client.Bosses.Targeting;

/// <summary>
/// Lets enemies that wake by their distance to the camera wake for every player in the room.
/// </summary>
/// <remarks>
/// Some machines, such as the Gruzzer's and the Giant Hopper's, measure their distance to the main camera and start
/// once it is below a threshold. The camera follows the local knight, so on the scene host only the host's view woke
/// them. Each other player's camera follows that player's knight, so the measure is made again from a camera standing
/// where the knight is, at the real camera's depth: the threshold counts that depth, and the distance at which an
/// enemy wakes stays the game's.
/// </remarks>
public sealed class CameraReach
{
    private readonly TargetPlayers _players;
    private readonly ILog _log;
    private Hook _enter;
    private Hook _update;

    public CameraReach(TargetPlayers players, ILog log)
    {
        _players = players;
        _log = log;
    }

    public void Register()
    {
        try
        {
            _enter = new Hook(typeof(GetDistance).GetMethod(nameof(GetDistance.OnEnter)),
                (Action<Action<GetDistance>, GetDistance>)OnEnter);
            _update = new Hook(typeof(GetDistance).GetMethod(nameof(GetDistance.OnUpdate)),
                (Action<Action<GetDistance>, GetDistance>)OnUpdate);
        }
        catch (Exception e)
        {
            _log.Error($"Enemies wake by the scene host's camera only: the distance hooks could not be installed: {e}");
        }
    }

    private void OnEnter(Action<GetDistance> original, GetDistance action)
    {
        original(action);
        Widen(action);
    }

    private void OnUpdate(Action<GetDistance> original, GetDistance action)
    {
        original(action);
        Widen(action);
    }

    // The nearest of the cameras counts, as one enemy wakes for whichever player comes close.
    private void Widen(GetDistance action)
    {
        try
        {
            GameObject camera = action.target?.Value;
            FsmFloat result = action.storeResult;
            if (camera == null || result == null || !camera.CompareTag("MainCamera")) return;
            GameObject self = action.Fsm.GetOwnerDefaultTarget(action.gameObject);
            if (self == null) return;

            Vector3 from = self.transform.position;
            float depth = camera.transform.position.z;
            foreach (GameObject knight in _players.OtherKnights())
            {
                Vector3 view = knight.transform.position;
                view.z = depth;
                float distance = Vector3.Distance(from, view);
                if (distance < result.Value) result.Value = distance;
            }
        }
        catch (Exception e)
        {
            _log.Error($"Could not widen a camera distance: {e}");
        }
    }
}
