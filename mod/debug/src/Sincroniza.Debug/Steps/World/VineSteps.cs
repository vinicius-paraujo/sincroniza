using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Cuts a vine platform in this copy as a nail would: the cut is the same whether this player swung or another
/// player's nail reached the vine here, which is how every copy in the room cuts it.
/// </summary>
public sealed class CutVineStep : IStep
{
    private readonly string _object;
    public CutVineStep(string obj) { _object = obj; }
    public string Description => $"cut the vine of {_object}";
    public void Start() { }

    public StepResult Poll()
    {
        if (!Game.InGame) return StepResult.Waiting(Game.Describe());
        VinePlatform platform = Object.FindObjectsOfType<VinePlatform>().FirstOrDefault(p => p.gameObject.name == _object);
        if (platform == null) return StepResult.Waiting($"no {_object} in {Game.Scene}");
        Rigidbody2D body = platform.GetComponent<Rigidbody2D>();
        VinePlatformCut cut = Resources.FindObjectsOfTypeAll<VinePlatformCut>().FirstOrDefault(c =>
            c != null && c.gameObject.scene == platform.gameObject.scene
            && (c.transform.IsChildOf(platform.transform) || (body != null && c.body == body)));
        if (cut == null)
            return StepResult.Failed($"{_object} has no vine to cut; children: "
                + string.Join(", ", platform.GetComponentsInChildren<Transform>(true).Select(t => t.name)));
        string before = $"kinematic {body?.isKinematic}, cut body {(cut.body == null ? "none" : cut.body.name)}";
        cut.Cut();
        return StepResult.Succeeded($"{_object} cut at {platform.transform.position}; before {before}; after kinematic {body?.isKinematic}, simulated {body?.simulated}");
    }
}

/// <summary>
/// Requires a cut vine platform to be down in this copy for one second: marked as cut, its body kinematic and still
/// inside the room. It may have landed, or been shown as fallen when the other player's cut arrived first, as a room
/// loaded after the cut shows it. A platform falling through the floor is never kinematic again.
/// </summary>
public sealed class ExpectVineLandedStep : IStep
{
    private readonly string _object;
    private float _since = -1;
    public ExpectVineLandedStep(string obj) { _object = obj; }
    public string Description => $"expect {_object} to land in the room";
    public void Start() { }

    public StepResult Poll()
    {
        if (!Game.InGame) return StepResult.Waiting(Game.Describe());
        VinePlatform platform = Object.FindObjectsOfType<VinePlatform>().FirstOrDefault(p => p.gameObject.name == _object);
        if (platform == null) return StepResult.Failed($"{_object} is gone from {Game.Scene}");
        Rigidbody2D body = platform.GetComponent<Rigidbody2D>();
        Vector3 at = platform.transform.position;
        // Landed by itself, or shown as fallen as when the room loads after the cut: either way still and marked.
        bool marked = (bool)typeof(VinePlatform).GetField("activated",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(platform);
        bool landed = body != null && body.isKinematic && marked && at.y > 0f;
        string state = body == null ? $"at {at}, no body" : $"at {at}, kinematic {body.isKinematic}, velocity {body.velocity}, "
            + $"simulated {body.simulated}, sleeping {body.IsSleeping()}, gravity {body.gravityScale}, constraints {body.constraints}, "
            + $"marked {marked}, fallen look {platform.activatedSprite != null && platform.activatedSprite.activeSelf}";
        if (!landed) { _since = -1; return StepResult.Waiting(state); }
        if (_since < 0) _since = Time.unscaledTime;
        return Time.unscaledTime - _since >= 1f ? StepResult.Succeeded(state) : StepResult.Waiting(state);
    }
}
