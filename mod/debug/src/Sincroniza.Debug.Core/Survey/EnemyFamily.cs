using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Debug.Core.Survey;

/// <summary>How an enemy finds the knight and how it reaches the other copies, which decides the fix it needs.</summary>
public enum EnemyFamily
{
    /// <summary>A machine holds the knight in a variable, which Sincroniza points at the nearest player.</summary>
    MachineVariable,

    /// <summary>A child trigger notices the knight entering a range, and only the local knight's hitbox sets it off.</summary>
    AlertRange,

    /// <summary>A C# component reads the local knight directly, with no machine variable in between.</summary>
    Component,

    /// <summary>HKMP does not track it, so it is never replicated whatever it aims at.</summary>
    Unregistered,

    /// <summary>
    /// Created during play from a prefab, such as a summon or a child, rather than placed in the room, and with no
    /// aim of its own to read. One that aims is classified by its aim, like any enemy placed in the room.
    /// </summary>
    Spawned,

    /// <summary>It walks or crawls a fixed path and never looks for the knight.</summary>
    PatrolOnly,
}

/// <summary>What an enemy shows about its aim and its sync, read from the room or from the game files.</summary>
public sealed class EnemyTraits
{
    /// <summary>The object's name as the room names it, such as "Buzzer 1" or "Hatcher Baby(Clone)".</summary>
    public string Name { get; set; } = "";

    /// <summary>Whether HKMP tracks it as an entity.</summary>
    public bool Registered { get; set; }

    /// <summary>Whether one of its machines refers to the knight through a variable.</summary>
    public bool AimsByVariable { get; set; }

    /// <summary>Whether a child holds an <c>AlertRange</c> trigger.</summary>
    public bool HasAlertRange { get; set; }

    /// <summary>The names of the components on it, to find those that read the knight themselves.</summary>
    public IReadOnlyCollection<string> Components { get; set; } = Array.Empty<string>();
}

/// <summary>Sorts enemies into families from their traits.</summary>
public static class EnemyFamilies
{
    /// <summary>The game's components that read <c>HeroController.instance</c> on their own.</summary>
    public static readonly IReadOnlyCollection<string> KnightReadingComponents = new[] { "Walker", "LineOfSightDetector" };

    private const string CloneSuffix = "(Clone)";

    /// <summary>
    /// The family of an enemy. An enemy can show more than one way of aiming; the order follows what must be fixed
    /// first: one HKMP does not track gains nothing from a better aim, and a machine variable is already retargeted,
    /// so only enemies without one fall to the range and component families. An enemy made during play that is
    /// tracked is judged by its aim like any other; only one with no aim to read is told apart as spawned.
    /// </summary>
    public static EnemyFamily Classify(EnemyTraits traits)
    {
        if (!traits.Registered) return EnemyFamily.Unregistered;
        if (traits.AimsByVariable) return EnemyFamily.MachineVariable;
        if (traits.HasAlertRange) return EnemyFamily.AlertRange;
        if (KnightReadingComponentsOf(traits).Any()) return EnemyFamily.Component;
        return IsSpawned(traits.Name) ? EnemyFamily.Spawned : EnemyFamily.PatrolOnly;
    }

    /// <summary>The components of an enemy that read the knight themselves.</summary>
    public static IEnumerable<string> KnightReadingComponentsOf(EnemyTraits traits) =>
        traits.Components.Where(component => KnightReadingComponents.Contains(component));

    /// <summary>Unity names every object made from a prefab during play with this suffix.</summary>
    public static bool IsSpawned(string name) => name.EndsWith(CloneSuffix, StringComparison.Ordinal);

    /// <summary>The name of the object a clone was made from: the name with one clone suffix taken off.</summary>
    public static string WithoutCloneSuffix(string name) =>
        IsSpawned(name) ? name.Substring(0, name.Length - CloneSuffix.Length) : name;
}
