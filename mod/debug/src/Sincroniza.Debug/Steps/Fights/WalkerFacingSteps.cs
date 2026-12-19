using System.Linq;
using System.Reflection;
using Hkmp.Api.Client;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

internal static class WalkerFacing
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly FieldInfo RightScale = typeof(Walker).GetField("rightScale", Private);
    private static readonly FieldInfo CurrentFacing = typeof(Walker).GetField("currentFacing", Private);

    // HKMP names the replica after the original with a clone suffix; the body that is shown is the one to read.
    public static Walker Find(string name) => Object.FindObjectsOfType<Walker>()
        .Where(walker => walker.name == name || walker.name == name + "(Clone)")
        .OrderByDescending(walker => walker.gameObject.activeInHierarchy)
        .FirstOrDefault();

    /// <summary>
    /// Where the shown body of a walker faces, 1 for right. A replica has no walker of its own, so the scale it
    /// receives is read against the original's, which every copy holds even while it is inactive.
    /// </summary>
    public static int Of(GameObject body, Walker original) =>
        body.transform.localScale.x * (float)RightScale.GetValue(original) >= 0f ? 1 : -1;

    public static Walker Original(string name) => Resources.FindObjectsOfTypeAll<Walker>()
        .FirstOrDefault(walker => walker.name == name && walker.gameObject.scene.name == Game.Scene);

    public static GameObject Shown(string name) => Object.FindObjectsOfType<Transform>()
        .Select(transform => transform.gameObject)
        .FirstOrDefault(body => body.name == name || body.name == name + "(Clone)");

    /// <summary>Where the walker that runs here means to face, which leads its scale during a turn.</summary>
    public static int Running(Walker walker) => (int)CurrentFacing.GetValue(walker);
}

/// <summary>Places the knight behind a walking enemy, at a distance along its back, as its scale shows it here.</summary>
public sealed class MoveBehindWalkerStep : IStep, IForcedStep
{
    private readonly string _walker;
    private readonly float _distance;

    public MoveBehindWalkerStep(string walker, float distance)
    {
        _walker = walker;
        _distance = distance;
    }

    public string Description => $"move the knight {_distance} units behind {_walker}";
    public void Start() { }

    public StepResult Poll()
    {
        Walker original = WalkerFacing.Original(_walker);
        GameObject body = WalkerFacing.Shown(_walker);
        if (original == null || body == null) return StepResult.Waiting($"waiting for {_walker}");
        int facing = WalkerFacing.Of(body, original);
        Vector3 destination = body.transform.position;
        destination.x -= facing * _distance;
        destination.z = HeroController.instance.transform.position.z;
        HeroController.instance.transform.position = destination;
        return StepResult.Succeeded($"at {Format.Position(destination)}, {_walker} facing {(facing > 0 ? "right" : "left")}");
    }
}

/// <summary>Waits until a walking enemy that runs on this copy faces the other player's knight.</summary>
public sealed class ExpectWalkerFacesRemoteStep : IStep
{
    private readonly string _walker;

    public ExpectWalkerFacesRemoteStep(string walker) => _walker = walker;

    public string Description => $"expect {_walker} to face the other player";
    public void Start() { }

    public StepResult Poll()
    {
        Walker walker = WalkerFacing.Find(_walker);
        IClientPlayer remote = HkmpMenu.Find()?.ClientManager?.Players
            .FirstOrDefault(player => player.IsInLocalScene && player.PlayerObject != null);
        if (walker == null || remote == null) return StepResult.Waiting($"waiting for {_walker} and the other player");
        float offset = remote.PlayerObject.transform.position.x - walker.transform.position.x;
        int facing = WalkerFacing.Running(walker);
        string detail = $"{_walker} facing {(facing > 0 ? "right" : "left")}, other player {offset:0.0} along x";
        return facing > 0 == offset > 0 ? StepResult.Succeeded(detail) : StepResult.Waiting(detail);
    }
}
