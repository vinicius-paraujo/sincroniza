using System.Linq;
using Hkmp.Api.Client;
using Sincroniza.Client.Session;
using Sincroniza.Client.Spectating;
using Sincroniza.Core.Session;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

public sealed class AssertSpectatorStep : IStep
{
    private readonly string _expected;
    public AssertSpectatorStep(string expected)
    {
        if (!new[] { "activeFight", "liveBoss", "remoteHidden", "remoteHiddenUntilLeft", "bench", "free", "returning", "waitingForTarget", "watching", "locked" }.Contains(expected))
            throw new ScenarioException($"Unknown spectator expectation '{expected}'.");
        _expected = expected;
    }
    public string Description => $"assert spectator {_expected}";
    public void Start() => _arena = Game.Scene;
    private string _arena;

    public StepResult Poll()
    {
        SpectatorClient client = Object.FindObjectOfType<SpectatorClient>();
        CombatPlayers combat = Object.FindObjectOfType<CombatPlayers>();
        HeroController hero = HeroController.instance;
        if (client == null || hero == null) return StepResult.Waiting("waiting for spectator client");
        if (_expected == "returning") return client.Phase.ToString() == "Returning" && !client.CameraReady
            ? StepResult.Succeeded("returning with the camera reveal still held") : StepResult.Waiting($"phase {client.Phase}");
        if (_expected == "waitingForTarget") return client.Phase.ToString() == "Watching" && !client.CameraReady
            && !client.WatchedPlayerId.HasValue ? StepResult.Succeeded("waiting in the arena with the camera reveal held")
            : StepResult.Waiting($"phase {client.Phase}, camera {client.CameraReady}, target {client.WatchedPlayerId}");
        if (_expected == "activeFight") return client.Fight?.Active == true
            ? StepResult.Succeeded($"fight {client.Fight.FightId}, instance {client.Fight.Instance}")
            : StepResult.Waiting("waiting for authoritative fight start");
        if (_expected == "liveBoss")
        {
            HealthManager boss = Object.FindObjectsOfType<HealthManager>(true).FirstOrDefault(enemy => enemy.gameObject.name == "False Knight New");
            PlayMakerFSM fsm = boss?.GetComponents<PlayMakerFSM>().FirstOrDefault(machine => machine.FsmName == "FalseyControl");
            return boss != null && boss.gameObject.activeInHierarchy && boss.hp > 0 && fsm != null && fsm.enabled
                ? StepResult.Succeeded($"boss alive: hp {boss.hp}, state {fsm.ActiveStateName}")
                : StepResult.Waiting($"boss {boss?.hp}, active {boss?.gameObject.activeInHierarchy}, state {fsm?.ActiveStateName}");
        }
        if (_expected == "remoteHidden")
        {
            IClientPlayer player = HkmpMenu.Find().ClientManager.Players.FirstOrDefault();
            if (player == null || combat.StatusOf(player.Id) != CombatStatus.Spectating || player.PlayerContainer == null)
                return StepResult.Waiting("waiting for remote spectator return");
            return !player.PlayerContainer.activeSelf && player.IsInLocalScene
                ? StepResult.Succeeded("remote spectator present and hidden") : StepResult.Waiting("remote not hidden or not present");
        }
        if (_expected == "remoteHiddenUntilLeft")
        {
            // The spectator stops spectating when the fight ends but stays in the arena until its bench loads.
            IClientPlayer player = HkmpMenu.Find().ClientManager.Players.FirstOrDefault();
            if (player == null || !player.IsInLocalScene)
                return StepResult.Succeeded($"remote spectator left first, status {(player == null ? "gone" : combat.StatusOf(player.Id).ToString())}");
            if (!Game.InGame || Game.Scene != _arena)
                return StepResult.Failed($"left the arena before the remote spectator, in {Game.Scene}");
            return player.PlayerContainer != null && player.PlayerContainer.activeSelf
                ? StepResult.Failed($"remote shown in the arena with status {combat.StatusOf(player.Id)}")
                : StepResult.Waiting($"remote hidden, status {combat.StatusOf(player.Id)}");
        }
        if (_expected == "free")
        {
            // A voluntary spectator never died: it leaves through the gate it came in by, with no bench respawn.
            PlayMakerFSM fade = GameCameras.instance?.cameraFadeFSM;
            if (client.Phase.ToString() != "None" || !Game.InGame || hero.cState.transitioning || fade?.ActiveStateName != "Normal"
                || !hero.acceptingInput)
                return StepResult.Waiting($"phase {client.Phase}, fade {fade?.ActiveStateName}, input {hero.acceptingInput}, {Game.Describe()}");
            return !combat.Spectating && !hero.cState.dead && hero.gameObject.layer == 9 && hero.GetComponent<MeshRenderer>().enabled
                ? StepResult.Succeeded($"free in {Game.Scene}, health {PlayerData.instance.health}")
                : StepResult.Failed($"left spectating without the living knight: layer {hero.gameObject.layer}, dead {hero.cState.dead}");
        }
        if (_expected == "bench")
        {
            if (client.Phase.ToString() != "None" || !Game.InGame || Game.Scene != PlayerData.instance.respawnScene)
                return StepResult.Waiting($"phase {client.Phase}, {Game.Describe()}");
            PlayMakerFSM fade = GameCameras.instance?.cameraFadeFSM;
            if (fade == null || fade.ActiveStateName != "Normal")
                return StepResult.Waiting($"bench loaded but camera fade is {fade?.ActiveStateName}");
            return !combat.Spectating && !hero.cState.dead && hero.gameObject.layer == 9 && PlayerData.instance.health > 0
                ? StepResult.Succeeded($"native bench respawn, health {PlayerData.instance.health}")
                : StepResult.Failed("bench did not restore the knight");
        }
        if (client.Phase.ToString() != "Watching" || !client.CameraReady) return StepResult.Waiting($"phase {client.Phase}, camera {client.CameraReady}");
        if (GameCameras.instance?.cameraFadeFSM?.ActiveStateName != "Normal")
            return StepResult.Waiting($"spectator camera fade is {GameCameras.instance?.cameraFadeFSM?.ActiveStateName}");
        if (DieStep.VisitedBench) return StepResult.Failed("the bench was loaded before spectator arrival");
        if (_expected == "locked" && GameManager.instance.cameraCtrl.lockZoneList.Count == 0)
            return StepResult.Waiting($"waiting for camera lock; knight {hero.transform.position}, " +
                $"areas {string.Join("; ", Object.FindObjectsOfType<CameraLockArea>().Select(area =>
                {
                    Collider2D collider = area.GetComponent<Collider2D>();
                    return $"{area.name}: enabled {collider?.enabled}, inside {collider?.OverlapPoint(hero.transform.position)}";
                }))}");
        IClientPlayer remote = HkmpMenu.Find().ClientManager.GetPlayer(client.WatchedPlayerId.Value);
        if (Vector2.Distance(hero.transform.position, remote.PlayerObject.transform.position) > 0.5f)
            return StepResult.Waiting("waiting for followed position");
        Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
        if (!combat.Spectating || hero.gameObject.layer != 2 || hero.GetComponent<MeshRenderer>().enabled
            || !body.isKinematic || !HeroBox.inactive || hero.acceptingInput)
            return StepResult.Failed($"spectator body: status {combat.LocalStatus}, layer {hero.gameObject.layer}, " +
                $"renderer {hero.GetComponent<MeshRenderer>().enabled}, kinematic {body.isKinematic}, " +
                $"inactive hitbox {HeroBox.inactive}, input {hero.acceptingInput}");
        return StepResult.Succeeded($"watching in {Game.Scene}, target {client.WatchedPlayerId}, layer 2, hidden, no input, locks {GameManager.instance.cameraCtrl.lockZoneList.Count}");
    }
}
