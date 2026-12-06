namespace Sincroniza.Core.Visuals;

public enum LookState
{
    Unknown,
    Skin,
    Native,
}

/// <summary>Why a body shows the game's own knight instead of a skin.</summary>
public enum NativeReason
{
    None,
    ChoseDefault,
    /// <summary>The skin is not downloaded here yet, or the site does not list it.</summary>
    SkinNotInstalled,
    /// <summary>The skin is listed and its files are on their way.</summary>
    Downloading,
    InvalidSheet,
    ChoiceUnknown,
}

public enum LookEventKind
{
    /// <summary>The renderer uses the texture of the chosen skin.</summary>
    SkinShown,
    /// <summary>The chosen skin has a sheet, but the renderer does not use it.</summary>
    SkinMissingFromRenderer,
    /// <summary>The body must show the game's knight, for <see cref="LookEvent.Reason"/>.</summary>
    Native,
    /// <summary>The body plays an animation of another sprite collection, which always uses the game's art.</summary>
    OtherCollection,
    /// <summary>The body left the room or went back to HKMP's pool.</summary>
    BodyLeft,
}

public readonly struct LookEvent
{
    private LookEvent(LookEventKind kind, SkinChoice skin, NativeReason reason)
    {
        Kind = kind;
        Skin = skin;
        Reason = reason;
    }

    public LookEventKind Kind { get; }
    public SkinChoice Skin { get; }
    public NativeReason Reason { get; }

    public static LookEvent Shown(SkinChoice skin) => new LookEvent(LookEventKind.SkinShown, skin, NativeReason.None);
    public static LookEvent Missing(SkinChoice skin) => new LookEvent(LookEventKind.SkinMissingFromRenderer, skin, NativeReason.None);
    public static LookEvent Native(NativeReason reason) => new LookEvent(LookEventKind.Native, SkinChoice.Default, reason);
    public static LookEvent OtherCollection { get; } = new LookEvent(LookEventKind.OtherCollection, SkinChoice.Default, NativeReason.None);
    public static LookEvent Left { get; } = new LookEvent(LookEventKind.BodyLeft, SkinChoice.Default, NativeReason.None);
}

/// <summary>What the owner does after a transition, and which line it writes.</summary>
public enum LookAction
{
    None,
    /// <summary>Hands the skin's texture to the body again, loading the sheet if needed.</summary>
    Deliver,
    /// <summary>Same as <see cref="Deliver"/>, and the reapplication is logged.</summary>
    Reapply,
    /// <summary>The body shows the game's knight; logged with the reason.</summary>
    ShowNative,
    /// <summary>The body started showing a skin; logged.</summary>
    LogApplied,
}

/// <summary>
/// The appearance of one body. A body in <see cref="LookState.Native"/> always carries the reason, and every change of
/// state produces exactly one action that the owner logs.
/// </summary>
public sealed class BodyLook
{
    public LookState State { get; private set; } = LookState.Unknown;
    public SkinChoice Skin { get; private set; }
    public NativeReason Reason { get; private set; }

    public LookAction Handle(LookEvent happened)
    {
        if (happened.Kind == LookEventKind.BodyLeft)
        {
            Set(LookState.Unknown, SkinChoice.Default, NativeReason.None);
            return LookAction.None;
        }
        switch (State)
        {
            case LookState.Unknown:
                return FromUnknownOrNative(happened);
            case LookState.Skin:
                switch (happened.Kind)
                {
                    case LookEventKind.SkinShown when happened.Skin == Skin: return LookAction.None;
                    case LookEventKind.SkinShown: return Applied(happened.Skin);
                    // The same skin lost from the renderer is a reapplication; another one is a new choice to deliver.
                    case LookEventKind.SkinMissingFromRenderer when happened.Skin == Skin: return LookAction.Reapply;
                    case LookEventKind.SkinMissingFromRenderer: return LookAction.Deliver;
                    case LookEventKind.Native: return Native(happened.Reason);
                    default: return LookAction.None;
                }
            default:
                if (happened.Kind == LookEventKind.Native && happened.Reason == Reason) return LookAction.None;
                return FromUnknownOrNative(happened);
        }
    }

    private LookAction FromUnknownOrNative(LookEvent happened)
    {
        switch (happened.Kind)
        {
            case LookEventKind.SkinShown: return Applied(happened.Skin);
            case LookEventKind.SkinMissingFromRenderer: return LookAction.Deliver;
            case LookEventKind.Native: return Native(happened.Reason);
            default: return LookAction.None;
        }
    }

    private LookAction Applied(SkinChoice skin)
    {
        Set(LookState.Skin, skin, NativeReason.None);
        return LookAction.LogApplied;
    }

    private LookAction Native(NativeReason reason)
    {
        Set(LookState.Native, SkinChoice.Default, reason);
        return LookAction.ShowNative;
    }

    private void Set(LookState state, SkinChoice skin, NativeReason reason)
    {
        State = state;
        Skin = skin;
        Reason = reason;
    }
}
