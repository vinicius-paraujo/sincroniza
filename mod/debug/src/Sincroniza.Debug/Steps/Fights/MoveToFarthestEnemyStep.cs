using System.Linq;
using Hkmp.Api.Client;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Places the knight on the active enemy of the room that is farthest from the other player's knight, so the two
/// knights split the room and each enemy has a nearest player to turn to, whatever the room's layout.
/// </summary>
public sealed class MoveToFarthestEnemyStep : IStep, IForcedStep
{
    private string _detail;

    public string Description => "move the knight to the enemy farthest from the other player";

    public void Start() { }

    public StepResult Poll()
    {
        IClientPlayer remote = HkmpMenu.Find()?.ClientManager?.Players
            .FirstOrDefault(player => player.IsInLocalScene && player.PlayerObject != null);
        if (remote == null) return StepResult.Waiting("waiting for the other player in the room");
        Vector2 other = remote.PlayerObject.transform.position;

        HealthManager farthest = Object.FindObjectsOfType<HealthManager>()
            .Where(enemy => enemy.gameObject.scene.name == Game.Scene && enemy.gameObject.activeInHierarchy)
            .OrderByDescending(enemy => Vector2.Distance(enemy.transform.position, other))
            .FirstOrDefault();
        // A room whose enemies appear only later in the story has nothing to split; the knight stays where it is.
        if (farthest == null) return StepResult.Succeeded($"no active enemy in {Game.Scene}; the knight stays");

        Vector3 destination = farthest.transform.position;
        destination.z = HeroController.instance.transform.position.z;
        HeroController.instance.transform.position = destination;
        _detail = $"on {farthest.name} at {Format.Position(destination)}, {Vector2.Distance(destination, other):0.0} from {remote.Username}";
        return StepResult.Succeeded(_detail);
    }
}
