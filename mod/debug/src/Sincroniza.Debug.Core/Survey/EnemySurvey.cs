using System.Collections.Generic;

namespace Sincroniza.Debug.Core.Survey;

/// <summary>
/// What one copy saw of the enemies of a room during a window: where each entity was shown, how many copies of it
/// were active, the states it went through and the loose parts of the room at the end.
/// </summary>
/// <remarks>
/// Both test copies run on the same machine, so the wall clock of the samples is shared and the two surveys can be
/// matched sample by sample.
/// </remarks>
public sealed class EnemySurvey
{
    /// <summary>Whether this copy was the scene host while it sampled.</summary>
    public bool Host { get; set; }

    public List<EnemySample> Samples { get; set; } = new List<EnemySample>();

    /// <summary>The active loose parts of the surveyed enemies at the end of the window.</summary>
    public List<PartSighting> Parts { get; set; } = new List<PartSighting>();

    /// <summary>Machine states and motion states seen, as <c>machine=state</c>.</summary>
    public HashSet<string> States { get; set; } = new HashSet<string>();

    /// <summary>
    /// Every active object of the surveyed kinds at the end, whether an original, a replica or anything else: a
    /// duplicate shows up here even when it belongs to no entity.
    /// </summary>
    public int VisibleCount { get; set; }

    /// <summary>The entities whose shown body was active at the end.</summary>
    public List<int> ActiveEntities { get; set; } = new List<int>();
}

/// <summary>One entity as one copy showed it at one instant.</summary>
public sealed class EnemySample
{
    /// <summary>Wall-clock milliseconds, shared by the copies on the same machine.</summary>
    public long Ms { get; set; }
    public int Id { get; set; }
    public string Name { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float ScaleX { get; set; }
    public float ScaleY { get; set; }

    /// <summary>How many of the entity's objects, original and replica, were active at once.</summary>
    public int ActiveCopies { get; set; }
}

/// <summary>An active loose part, such as a cover a turret took out of its body, and where it was.</summary>
public sealed class PartSighting
{
    public string Name { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
}
