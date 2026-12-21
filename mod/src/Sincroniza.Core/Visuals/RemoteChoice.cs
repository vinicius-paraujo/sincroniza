namespace Sincroniza.Core.Visuals;

public enum ChoiceState
{
    Unknown,
    Requested,
    Known,
    Ended,
}

public enum ChoiceAction
{
    None,
    /// <summary>Asks the server for this player's choice and starts the request deadline.</summary>
    Request,
    /// <summary>Sends the request again; the previous one went unanswered.</summary>
    RequestAgain,
    /// <summary>The choice was stored; logged.</summary>
    Store,
    /// <summary>The choice was forgotten.</summary>
    Forget,
}

/// <summary>
/// The skin choice of one remote player as this copy knows it. The server is the source: a connected player whose
/// choice is unknown is asked for, and asked again until the answer arrives.
/// </summary>
public sealed class RemoteChoice
{
    /// <summary>How long an unanswered request waits before it is sent again.</summary>
    public const float RequestSeconds = 2f;

    private float _waited;

    public ChoiceState State { get; private set; } = ChoiceState.Unknown;
    public SkinChoice Visual { get; private set; }
    public SkinChoice Hud { get; private set; }
    public uint Sequence { get; private set; }

    /// <summary>The player is connected; a choice still unknown is requested.</summary>
    public ChoiceAction Connected()
    {
        if (State != ChoiceState.Unknown) return ChoiceAction.None;
        State = ChoiceState.Requested;
        _waited = 0;
        return ChoiceAction.Request;
    }

    /// <summary>Time passed; an unanswered request past its deadline is sent again.</summary>
    public ChoiceAction Elapse(float seconds)
    {
        if (State != ChoiceState.Requested) return ChoiceAction.None;
        _waited += seconds;
        if (_waited < RequestSeconds) return ChoiceAction.None;
        _waited = 0;
        return ChoiceAction.RequestAgain;
    }

    public ChoiceAction Received(SkinChoice visual, uint sequence) => Received(visual, SkinChoice.Default, sequence);

    public ChoiceAction Received(SkinChoice visual, SkinChoice hud, uint sequence)
    {
        switch (State)
        {
            case ChoiceState.Unknown:
            case ChoiceState.Requested:
                return Store(visual, hud, sequence);
            case ChoiceState.Known:
                // Reliable delivery can still reorder an older state behind a newer one.
                return (int)(sequence - Sequence) > 0 ? Store(visual, hud, sequence) : ChoiceAction.None;
            default:
                return ChoiceAction.None;
        }
    }

    /// <summary>The player left the server, or this copy disconnected.</summary>
    public ChoiceAction Left()
    {
        if (State == ChoiceState.Ended) return ChoiceAction.None;
        State = ChoiceState.Ended;
        return ChoiceAction.Forget;
    }

    /// <summary>An exception escaped the owner; the choice is rebuilt from the server.</summary>
    public ChoiceAction Failure()
    {
        if (State == ChoiceState.Unknown || State == ChoiceState.Ended) return ChoiceAction.None;
        State = ChoiceState.Unknown;
        Visual = Hud = SkinChoice.Default;
        Sequence = 0;
        return ChoiceAction.Forget;
    }

    private ChoiceAction Store(SkinChoice visual, SkinChoice hud, uint sequence)
    {
        State = ChoiceState.Known;
        Visual = visual;
        Hud = hud;
        Sequence = sequence;
        return ChoiceAction.Store;
    }
}
