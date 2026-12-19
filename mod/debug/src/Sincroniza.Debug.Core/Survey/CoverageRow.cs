using System.Collections.Generic;
using Newtonsoft.Json;

namespace Sincroniza.Debug.Core.Survey;

/// <summary>
/// One enemy of a room in the coverage survey: its family, whether it reaches the other copies and what it aims
/// at. One row per line of a JSONL file, matched by kind against the survey of the game files.
/// </summary>
public sealed class CoverageRow
{
    [JsonProperty("scene")] public string Scene { get; set; } = "";
    [JsonProperty("copy")] public string Copy { get; set; } = "";
    [JsonProperty("sceneHost")] public bool SceneHost { get; set; }
    [JsonProperty("go")] public string Name { get; set; } = "";
    [JsonProperty("kind")] public string Kind => EnemyKinds.KindOf(Name);
    [JsonProperty("id")] public int? Id { get; set; }
    [JsonProperty("family")] public string Family { get; set; } = "";
    [JsonProperty("registered")] public bool Registered { get; set; }

    /// <summary>The HKMP role on this copy, which says whether it is replicated and who drives it.</summary>
    [JsonProperty("role")] public string Role { get; set; } = "";

    /// <summary>The knight it aims at, by player name, where its machines run on this copy; null elsewhere.</summary>
    [JsonProperty("aim")] public string Aim { get; set; }

    [JsonProperty("aimsByVariable")] public bool AimsByVariable { get; set; }
    [JsonProperty("alertRange")] public bool HasAlertRange { get; set; }
    [JsonProperty("knightComponents")] public List<string> KnightComponents { get; set; } = new List<string>();
    [JsonProperty("active")] public bool Active { get; set; }

    /// <summary>The nearest eligible knight, where its machines run on this copy and the policy is checked.</summary>
    [JsonProperty("nearest", NullValueHandling = NullValueHandling.Ignore)] public string Nearest { get; set; }

    /// <summary>
    /// The target policy on this enemy, where it is checked: "kept" when the policy would keep its aim, "wrong" when
    /// it would not, "dormant" when none of its machines runs, so it has chosen nothing yet.
    /// </summary>
    [JsonProperty("policy", NullValueHandling = NullValueHandling.Ignore)] public string Policy { get; set; }

    public string ToJson() => JsonConvert.SerializeObject(this);
}
