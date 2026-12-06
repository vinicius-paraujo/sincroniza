using UnityEngine;

namespace Sincroniza.Client.Currency;

public sealed class EnemyCoinBody : MonoBehaviour
{
    internal EnemyCoinView View { get; set; }

    /// <summary>The server's number for this coin, the same in every game; zero before the server answers or when not shared.</summary>
    public uint SharedId => View?.Id ?? 0;

    /// <summary>True once the place this coin rests at is final: reported by this game, or received from the game that made it.</summary>
    public bool Placed => View != null && (View.Made ? View.RestReported : View.Placed);
}

internal sealed class EnemyCoinView
{
    internal GeoControl Control;
    internal string Scene;
    internal uint Token;
    internal uint Id;
    internal bool Picked;
    // Only the game that made a coin reports where it came to rest, once; the others take that place.
    internal bool Made;
    internal bool RestReported;
    internal bool Placed;
    internal float StillSince = -1;
    internal Reward Reward;
    internal bool Current => Control != null && Control.GetComponent<EnemyCoinBody>()?.View == this;

    // A hidden coin still falls, so it appears where it would have been had it been shown from the start.
    internal void Show(bool shown)
    {
        if (Current) Display(Control, shown);
    }

    internal static void Display(GeoControl control, bool shown)
    {
        foreach (Renderer part in control.GetComponentsInChildren<Renderer>()) part.enabled = shown;
        foreach (Collider2D part in control.GetComponents<Collider2D>())
        {
            if (!part.isTrigger) continue;
            part.enabled = shown;
        }
    }

    internal void Remove()
    {
        if (Current) Control.Disable(0);
    }
}

/// <summary>The reward a coin was made for, as the server names it to decide which game is paid.</summary>
internal sealed class Reward
{
    internal uint Claim;
    internal string Source;
    internal string State;
    internal int Number;
}
