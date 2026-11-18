using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Calls the Sincroniza waiting indicator directly, so its look can be captured without two players.
    /// The development mod does not reference Sincroniza, so the indicator is reached by name.
    /// </summary>
    public sealed class DriveIndicatorStep : IStep
    {
        private const string IndicatorType = "Sincroniza.Client.Barrier.WaitingIndicator";

        private readonly string _method;
        private readonly object[] _args;
        private string _failure;

        public DriveIndicatorStep(string method, params object[] args)
        {
            _method = method;
            _args = args;
        }

        public string Description => $"indicator {_method}({string.Join(", ", _args.Select(a => a.ToString()).ToArray())})";

        public void Start()
        {
            var indicator = Object.FindObjectsOfType<MonoBehaviour>().FirstOrDefault(b => b.GetType().FullName == IndicatorType);
            if (indicator == null)
            {
                _failure = "the Sincroniza waiting indicator is not loaded";
                return;
            }

            indicator.GetType().GetMethod(_method).Invoke(indicator, _args);
        }

        public StepResult Poll() => _failure == null ? StepResult.Succeeded() : StepResult.Failed(_failure);
    }
}
