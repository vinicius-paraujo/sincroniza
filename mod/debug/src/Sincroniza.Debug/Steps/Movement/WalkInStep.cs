using System.Collections.Generic;
using System.Linq;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Bosses;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Bosses.Retreat;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Takes the knight from the arena's door to where it waits along the fight's recorded way out, walked the other
/// way by the same retreat a knight giving up uses, so the Helper carries it wherever walking alone would stop.
/// It ends once the fight's wait holds the knight, or when the retreat gives the knight back at the way's end.
/// </summary>
public sealed class WalkInStep : IStep
{
    private readonly string _fight;
    private WaitRetreat _retreat;

    public WalkInStep(string fight) { _fight = fight; }

    public string Description => $"walk into {_fight} along its way out, reversed";

    public void Start() { }

    public StepResult Poll()
    {
        if (HeroController.instance == null || !Game.InControl && _retreat == null) return StepResult.Waiting(Game.Describe());
        if (BarrierProbe.Client?.WaitingAt == _fight) return End($"held by the wait at {HeroController.instance.transform.position}");
        if (_retreat == null)
        {
            BossFight fight = EmbeddedBossLoader.Load(new RetreatRecorderKey.ModLog()).All.FirstOrDefault(f => f.Id == _fight);
            WaitGateSettings gate = fight?.WaitGate;
            List<RetreatPoint> way = gate == null ? null
                : new[] { gate.Path, gate.LeftPath, gate.RightPath }.FirstOrDefault(p => p != null && p.Count > 0);
            if (way == null) return StepResult.Failed($"{_fight} has no recorded way out");
            var inward = new WaitGateSettings { Door = gate.Door, Exit = gate.Exit, Path = Enumerable.Reverse(way).ToList() };
            _retreat = new WaitRetreat();
            if (!_retreat.Begin(inward, _ => false, RetreatSide.Single)) return StepResult.Failed("the retreat could not start");
        }
        return _retreat.Tick() ? End($"given back at {HeroController.instance.transform.position}") : StepResult.Waiting("walking in");
    }

    private StepResult End(string message)
    {
        _retreat?.Finish();
        _retreat = null;
        return StepResult.Succeeded(message);
    }
}
