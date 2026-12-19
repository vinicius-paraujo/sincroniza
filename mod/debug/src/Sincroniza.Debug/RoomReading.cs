using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Hkmp.Api.Client;
using HutongGames.PlayMaker;
using Sincroniza.Debug.Core.Hitboxes;
using Sincroniza.Debug.Steps;
using UnityEngine;

namespace Sincroniza.Debug;

/// <summary>One enemy of the room as this copy holds it: its HKMP entity, if any, and who drives it.</summary>
public sealed class EnemyReading
{
    /// <summary>The HKMP entity id, or null for an enemy HKMP does not track.</summary>
    public ushort? Id { get; set; }
    public GameObject Original { get; set; }
    public GameObject Replica { get; set; }
    public HitboxRole Role { get; set; }

    /// <summary>Whether this copy runs the replica rather than the original.</summary>
    public bool RunsReplica { get; set; }

    /// <summary>The body whose machines run on this copy.</summary>
    public GameObject Running => RunsReplica ? Replica : Original;

    /// <summary>The knight the running body aims at, or null; only set where the machines decide here.</summary>
    public GameObject Aim { get; set; }
}

/// <summary>
/// What this copy holds of the room at one moment: every enemy with who drives it and what it aims at, and every
/// knight. Both the hitbox outlines and the enemy survey read the room through it, so they never disagree.
/// </summary>
public sealed class RoomReading
{
    // The same names the targeting of ordinary enemies looks for, with the variable Sincroniza installs first.
    private static readonly string[] AimNames = { "Sincroniza Target", "Hero", "Knight", "Target", "Player", "Hero Obj", "Hero Object" };

    public static readonly RoomReading Empty = new RoomReading();

    public bool Online { get; private set; }
    public bool SceneHost { get; private set; }
    public List<EnemyReading> Enemies { get; } = new List<EnemyReading>();

    /// <summary>Every knight in the room with the name it is reported by: "this knight" or the player's name.</summary>
    public Dictionary<GameObject, string> Knights { get; } = new Dictionary<GameObject, string>();

    /// <summary>The knights in the order they were found, the local one first.</summary>
    public List<KeyValuePair<GameObject, HitboxRole>> KnightRoles { get; } = new List<KeyValuePair<GameObject, HitboxRole>>();

    public static RoomReading Take()
    {
        var room = new RoomReading();
        IClientManager manager = HkmpMenu.Find()?.ClientManager;
        IDictionary entities = manager == null ? null : HandoverSnapshotStep.Entities(manager);
        room.Online = entities != null && entities.Count > 0;
        room.SceneHost = manager != null && manager.IsSceneHost;
        var known = new HashSet<GameObject>();
        if (entities != null)
        {
            foreach (DictionaryEntry entry in entities) room.Enemies.Add(ReadEntity((ushort)entry.Key, entry.Value, known));
        }
        foreach (HealthManager health in UnityEngine.Object.FindObjectsOfType<HealthManager>())
        {
            GameObject body = health.gameObject;
            if (body.scene.name != Game.Scene || known.Contains(body)) continue;
            room.Enemies.Add(new EnemyReading { Original = body, Role = HitboxRole.Untracked });
        }
        room.ReadKnights(manager);
        // Only machines that run here decide anything; a replica's variables say nothing about the host's choice.
        foreach (EnemyReading enemy in room.Enemies)
        {
            if (!DecidesHere(enemy.Role)) continue;
            // Arena controllers and gates hold the knight too, but only enemies chase it.
            if (enemy.Running == null || enemy.Running.GetComponent<HealthManager>() == null) continue;
            enemy.Aim = room.AimOf(enemy.Running);
        }
        return room;
    }

    /// <summary>
    /// Whether the machines of an enemy with this role run on this copy: those of the scene host, those HKMP does not
    /// track and those that run on every copy. A replica only follows what the scene host decided.
    /// </summary>
    public static bool DecidesHere(HitboxRole role) =>
        role == HitboxRole.HostEntity || role == HitboxRole.Untracked || role == HitboxRole.Shared;

    /// <summary>The name a knight is reported by, or its object's name when it is no knight of the room.</summary>
    public string NameOf(GameObject knight) =>
        knight == null ? "none" : Knights.TryGetValue(knight, out string name) ? name : knight.name;

    private void ReadKnights(IClientManager manager)
    {
        HeroController hero = HeroController.instance;
        if (hero != null) AddKnight(hero.gameObject, "this knight", HitboxRoles.ForLocalKnight(SceneHost));
        if (manager == null) return;
        foreach (IClientPlayer player in manager.Players)
        {
            if (player.IsInLocalScene && player.PlayerObject != null) AddKnight(player.PlayerObject, player.Username, HitboxRole.RemoteKnight);
        }
    }

    private void AddKnight(GameObject knight, string name, HitboxRole role)
    {
        Knights[knight] = name;
        KnightRoles.Add(new KeyValuePair<GameObject, HitboxRole>(knight, role));
    }

    private static EnemyReading ReadEntity(ushort id, object entity, HashSet<GameObject> known)
    {
        Type type = entity.GetType();
        object pair = type.GetProperty("Object").GetValue(entity, null);
        var original = (GameObject)pair.GetType().GetProperty("Host").GetValue(pair, null);
        var replica = (GameObject)pair.GetType().GetProperty("Client").GetValue(pair, null);
        bool runsReplica = !(bool)type.GetProperty("IsHost", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(entity);
        if (original != null) known.Add(original);
        if (replica != null) known.Add(replica);
        // HKMP names the empty stand-in of an entity that runs everywhere this way.
        bool hasReplica = replica == null || !replica.name.EndsWith(" (no replica)", StringComparison.Ordinal);
        bool originalActive = original != null && original.activeInHierarchy;
        bool replicaActive = replica != null && replica.activeInHierarchy;
        return new EnemyReading
        {
            Id = id,
            Original = original,
            Replica = replica,
            RunsReplica = runsReplica,
            Role = HitboxRoles.ForEntity(runsReplica, originalActive, replicaActive, hasReplica),
        };
    }

    /// <summary>The knight the machines of a body aim at, or null when none holds a knight.</summary>
    private GameObject AimOf(GameObject body)
    {
        foreach (string name in AimNames)
        {
            foreach (PlayMakerFSM fsm in body.GetComponents<PlayMakerFSM>())
            {
                if (!fsm.enabled) continue;
                FsmGameObject variable = fsm.FsmVariables.FindFsmGameObject(name) ?? FsmVariables.GlobalVariables.FindFsmGameObject(name);
                GameObject knight = KnightOf(variable?.Value);
                if (knight != null) return knight;
            }
        }
        return null;
    }

    // A machine may hold a part of the knight, such as its hitbox child, so the knight above it is the aim.
    private GameObject KnightOf(GameObject held)
    {
        for (Transform at = held == null ? null : held.transform; at != null; at = at.parent)
        {
            if (Knights.ContainsKey(at.gameObject)) return at.gameObject;
        }
        return null;
    }
}
