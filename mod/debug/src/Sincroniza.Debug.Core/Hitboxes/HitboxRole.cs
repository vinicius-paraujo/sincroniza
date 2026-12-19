namespace Sincroniza.Debug.Core.Hitboxes;

/// <summary>Who drives a body shown on this copy, which decides the colour of its hitboxes.</summary>
public enum HitboxRole
{
    /// <summary>An entity whose original runs here because this copy is the scene host.</summary>
    HostEntity,

    /// <summary>An entity whose replica runs here, driven by the scene host on another copy.</summary>
    Replica,

    /// <summary>An entity shown with nothing driving it, or shown twice: always a fault.</summary>
    Broken,

    /// <summary>An entity that runs on every copy by design, such as an arena controller, so it has no replica.</summary>
    Shared,

    /// <summary>An enemy of the room that is no HKMP entity, so it is never replicated.</summary>
    Untracked,

    /// <summary>The knight of this copy while it is the scene host.</summary>
    HostKnight,

    /// <summary>The knight of this copy while another copy is the scene host.</summary>
    GuestKnight,

    /// <summary>The knight of another player in the same room.</summary>
    RemoteKnight,
}

/// <summary>Decides the role of each body from what this copy knows of it.</summary>
public static class HitboxRoles
{
    /// <summary>The role of an HKMP entity.</summary>
    /// <param name="runsReplica">Whether this copy runs the replica rather than the original.</param>
    /// <param name="originalActive">Whether the original is active in the room.</param>
    /// <param name="replicaActive">Whether the replica is active in the room.</param>
    /// <param name="hasReplica">Whether the entity has a replica at all, rather than an empty stand-in.</param>
    public static HitboxRole ForEntity(bool runsReplica, bool originalActive, bool replicaActive, bool hasReplica = true)
    {
        // Its original is meant to be active on every copy, so neither body shown says anything about the host.
        if (!hasReplica) return HitboxRole.Shared;
        // Both bodies shown means the player sees the enemy twice.
        if (originalActive && replicaActive) return HitboxRole.Broken;
        // A replica shown while this copy runs the original has no one driving it.
        if (!runsReplica && replicaActive) return HitboxRole.Broken;
        return runsReplica ? HitboxRole.Replica : HitboxRole.HostEntity;
    }

    /// <summary>The role of the knight of this copy.</summary>
    public static HitboxRole ForLocalKnight(bool sceneHost) => sceneHost ? HitboxRole.HostKnight : HitboxRole.GuestKnight;
}
