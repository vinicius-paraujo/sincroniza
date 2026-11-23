using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Moves the knight to a room through one of its gates, as a normal room transition would,
/// and waits until the room is loaded. A spectator's knight never regains control, so control
/// is not part of the condition.
/// </summary>
public sealed class GoToSceneStep : IStep
{
    private readonly string _scene;
    private readonly string _gate;
    private readonly string _anchor;
    private readonly string _from;
    private float _readySince;
    private string _lastReason;

    public GoToSceneStep(string scene, string gate, string anchor = null, string from = null)
    {
        _scene = scene;
        _gate = gate;
        _anchor = anchor;
        _from = from;
    }

    public string Description => $"go to {_scene} through {_gate}";

    public void Start()
    {
        // Some rooms load their boss only for a knight that walked in through a given passage of the room
        // before; the passage is what the game remembers of the walk.
        if (_from != null) TransitionPoint.lastEntered = _from;
        GameManager.instance.BeginSceneTransition(new GameManager.SceneLoadInfo
        {
            SceneName = _scene,
            EntryGateName = _gate,
            EntryDelay = 0f,
            WaitForSceneTransitionCameraFade = true,
            Visualization = GameManager.SceneLoadVisualizations.Default,
        });
    }

    public StepResult Poll()
    {
        StepResult result = Check();
        Trace(result);
        return result;
    }

    /// <summary>
    /// Logs each change of the reason the step waits, with the knight's position and control, so that a room
    /// that is never reached shows where the knight was and what held it.
    /// </summary>
    private void Trace(StepResult result)
    {
        string reason = $"{result.State} {result.Message}";
        if (reason == _lastReason) return;
        _lastReason = reason;
        HeroController hero = HeroController.instance;
        string knight = hero == null
            ? "no knight"
            : $"knight at {(Vector2)hero.transform.position}, input {hero.acceptingInput}, "
              + $"transitioning {hero.cState.transitioning}, state {GameManager.instance?.gameState}";
        Modding.Logger.Log($"[Sincroniza Debug] goToScene {_scene}: {reason}; scene {Game.Scene}; {knight}");
    }

    private StepResult Check()
    {
        if (!Game.InGame || Game.Scene != _scene) return StepResult.Waiting(Game.Describe());
        // A knight taken from a bench never got up, and the bench it left can still finish seating it during the
        // transition: on arrival the step does what getting up does, clearing the bench and giving control back,
        // or the quick map and other bench-gated actions stay refused.
        if (PlayerData.instance.GetBool("atBench"))
        {
            HeroController benched = HeroController.instance;
            if (benched.cState.transitioning) return StepResult.Waiting(Game.Describe());
            PlayerData.instance.SetBool("atBench", false);
            if (benched.controlReqlinquished) benched.RegainControl();
        }
        if (_anchor != null)
        {
            if (!Game.InControl) { _readySince = 0f; return StepResult.Waiting(Game.Describe()); }
            if (_readySince == 0f) _readySince = UnityEngine.Time.unscaledTime;
            if (UnityEngine.Time.unscaledTime - _readySince < 0.25f) return StepResult.Waiting("waiting for stable entry control");
            GameObject anchor = UnityEngine.GameObject.Find(_anchor)
                ?? UnityEngine.Object.FindObjectsOfType<UnityEngine.Transform>(true)
                    .Where(item => item.gameObject.scene.name == _scene || item.gameObject.scene.name == _scene + "_boss")
                    .FirstOrDefault(item => item.name == _anchor)?.gameObject;
            if (anchor == null) return StepResult.Waiting("waiting for scene anchor " + _anchor);
            // A gate at the edge of a room can lead straight out while the next step waits for scene ownership.
            HeroController hero = HeroController.instance;
            Collider2D area = anchor.GetComponent<UnityEngine.Collider2D>();
            hero.transform.position = area != null ? area.bounds.center : anchor.transform.position;
            hero.GetComponent<UnityEngine.Rigidbody2D>().velocity = UnityEngine.Vector2.zero;
        }
        return StepResult.Succeeded();
    }
}
