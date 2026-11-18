using System.Linq;
using Hkmp.Api.Client;
using Sincroniza.Core.Benches;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

internal static class Bench
{
    public static PlayMakerFSM Fsm() => Object.FindObjectsOfType<PlayMakerFSM>()
        .FirstOrDefault(fsm => fsm.FsmName == "Bench Control" && fsm.Fsm.GetState("Start Rest") != null);
}

public sealed class ExpectBenchCapacityStep : IStep
{
    private readonly int _count;
    public ExpectBenchCapacityStep(int count) => _count = count;
    public string Description => $"expect the bench to fit {_count} seats";
    public void Start() { }
    public StepResult Poll()
    {
        PlayMakerFSM bench = Bench.Fsm();
        if (bench == null) return StepResult.Waiting("waiting for the bench");
        float width = Sincroniza.Client.Benches.BenchGeometry.Width(bench.gameObject);
        int count = BenchSeats.Count(width);
        string detail = $"width {width:0.00}, seats {count}, expected {_count}";
        return count == _count ? StepResult.Succeeded(detail) : StepResult.Failed(detail);
    }
}

public sealed class ExpectRemoteSeatStep : IStep
{
    private readonly string _username;
    private readonly int _seat;
    private float _stableSince = -1f;
    public ExpectRemoteSeatStep(string username, int seat) { _username = username; _seat = seat; }
    public string Description => $"expect {_username} visible in seat {_seat} for two seconds";
    public void Start() { }
    public StepResult Poll()
    {
        PlayMakerFSM bench = Bench.Fsm();
        IClientPlayer player = HkmpMenu.Find().ClientManager.Players.FirstOrDefault(p => p.Username == _username);
        if (bench == null || player?.PlayerObject == null || !player.IsInLocalScene)
            return StepResult.Waiting("waiting for the remote player at the bench");
        float offset = player.PlayerObject.transform.position.x - bench.transform.position.x;
        bool matches = Mathf.Abs(offset - BenchSeats.Offset(_seat)) <= 0.1f;
        if (!matches) _stableSince = -1f;
        else if (_stableSince < 0f) _stableSince = Time.unscaledTime;
        return matches && Time.unscaledTime - _stableSince >= 2f
            ? StepResult.Succeeded($"{_username} offset {offset:0.00}")
            : StepResult.Waiting($"{_username} offset {offset:0.00}, expected {BenchSeats.Offset(_seat):0.00}");
    }
}

// Stands the knight beside the bench and starts the game's own "sit" flow, as pressing up there would.
public sealed class SitOnBenchStep : IStep
{
    private readonly float _offset;
    private bool _placed;
    private float _since;

    public SitOnBenchStep(float offset)
    {
        _offset = offset;
    }

    public string Description => $"sit on the bench from {_offset} units away";

    public void Start() { }

    public StepResult Poll()
    {
        PlayMakerFSM bench = Bench.Fsm();
        HeroController hero = HeroController.instance;
        if (bench == null || hero == null) return StepResult.Waiting("waiting for the bench");

        if (!_placed)
        {
            Vector3 position = hero.transform.position;
            hero.transform.position = new Vector3(bench.transform.position.x + _offset, position.y + 0.3f, position.z);
            hero.GetComponent<Rigidbody2D>().isKinematic = false;
            hero.AffectedByGravity(true);
            hero.StartAnimationControl();
            hero.RegainControl();
            _placed = true;
            _since = Time.time;
            return StepResult.Waiting("landing");
        }

        if (Time.time - _since < 0.6f || !hero.cState.onGround) return StepResult.Waiting("landing");
        bench.SetState("Hide Prompt");
        return StepResult.Succeeded($"sitting from x {hero.transform.position.x}, bench at {bench.transform.position.x}");
    }
}

public sealed class GetUpStep : IStep
{
    public string Description => "get up from the bench";

    public void Start() { }

    public StepResult Poll()
    {
        if (Game.InControl && !PlayerData.instance.atBench) return StepResult.Succeeded("already standing");
        PlayMakerFSM bench = Bench.Fsm();
        if (bench == null || bench.ActiveStateName != "Resting") return StepResult.Waiting($"bench in {bench?.ActiveStateName}");
        bench.SendEvent("GET UP");
        return StepResult.Succeeded();
    }
}

// Waits until the knight sits in the given seat: at the bench, at the seat's offset from the centre.
public sealed class ExpectSeatStep : IStep
{
    private const float Tolerance = 0.2f;
    private readonly int _seat;
    private readonly bool _strict;
    private float _stableSince = -1f;

    public ExpectSeatStep(int seat, bool strict = false)
    {
        _seat = seat;
        _strict = strict;
    }

    public string Description => $"expect to sit in seat {_seat}";

    public void Start() { }

    public StepResult Poll()
    {
        PlayMakerFSM bench = Bench.Fsm();
        HeroController hero = HeroController.instance;
        if (bench == null || hero == null) return StepResult.Waiting("waiting for the bench");

        float offset = hero.transform.position.x - bench.transform.position.x;
        float expected = BenchSeats.Offset(_seat);
        string state = $"offset {offset:0.00}, expected {expected:0.00}, at bench {PlayerData.instance.atBench}, bench state {bench.ActiveStateName}";
        bool resting = PlayerData.instance.atBench && bench.ActiveStateName == "Resting";
        bool matches = Mathf.Abs(offset - expected) <= Tolerance;
        if (_strict && resting && !matches) return StepResult.Failed(state);
        if (!resting || !matches) _stableSince = -1f;
        else if (_stableSince < 0f) _stableSince = Time.unscaledTime;
        return resting && matches && (!_strict || Time.unscaledTime - _stableSince >= 2f)
            ? StepResult.Succeeded(state) : StepResult.Waiting(state);
    }
}
