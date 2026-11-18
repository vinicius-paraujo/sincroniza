using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Bosses.Retreat;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Replaces one side of a fight's way out, for this session, with a path read from a file, such as one with a
    /// jump the knight cannot make, so what happens to a knight stuck on its way can be reproduced.
    /// </summary>
    public sealed class SetWayOutStep : IStep
    {
        private readonly string _fight;
        private readonly RetreatSide _side;
        private readonly string _file;

        public SetWayOutStep(string fight, string side, string file)
        {
            _fight = fight;
            _side = side == "left" ? RetreatSide.Left : side == "right" ? RetreatSide.Right : RetreatSide.Single;
            _file = file;
        }

        public string Description => $"replace the {_side} way out of {_fight} with {Path.GetFileName(_file)}";
        public void Start() { }

        public StepResult Poll()
        {
            var client = BarrierProbe.Client;
            if (client == null) return StepResult.Waiting("waiting for the barrier client");
            var starts = Modding.ReflectionHelper.GetField<Sincroniza.Client.Barrier.BarrierClient, Sincroniza.Client.Barrier.FightStarts>(client, "_starts");
            var gate = starts?.Fight(_fight)?.WaitGate;
            if (gate == null) return StepResult.Failed($"{_fight} has no waiting gate");
            if (!File.Exists(_file)) return StepResult.Failed($"{_file} not found");
            var path = JsonConvert.DeserializeObject<List<RetreatPoint>>(File.ReadAllText(_file));
            if (path == null || path.Count == 0) return StepResult.Failed($"{_file} holds no points");
            gate.SetPath(_side, path);
            return StepResult.Succeeded($"{path.Count} points, ending at ({path[path.Count - 1].X:0.0}, {path[path.Count - 1].Y:0.0})");
        }
    }
}
