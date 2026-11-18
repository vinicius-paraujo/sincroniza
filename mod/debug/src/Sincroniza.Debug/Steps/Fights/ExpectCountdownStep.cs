using System.Linq;
using Sincroniza.Client.Barrier;
using Sincroniza.Debug.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Waits until the fight-start countdown is on screen: the band announces the fight and a number from the
    /// countdown is visible, while the knight still waits.
    /// </summary>
    public sealed class ExpectCountdownStep : IStep
    {
        private readonly string _number;

        public ExpectCountdownStep(string number) { _number = number; }

        public string Description => $"see the countdown showing {_number}";
        public void Start() { }

        public StepResult Poll()
        {
            var indicator = Object.FindObjectOfType<WaitingIndicator>();
            if (indicator == null) return StepResult.Waiting("waiting for the indicator");
            var texts = indicator.GetComponentsInChildren<Text>();
            var number = texts.FirstOrDefault(t => t.name == "Countdown");
            var title = texts.FirstOrDefault(t => t.name == "Title");
            if (number == null || !number.enabled) return StepResult.Waiting("waiting for the countdown");
            if (BarrierProbe.Client.WaitingAt == null) return StepResult.Failed("the knight is no longer waiting during the countdown");
            if (number.text != _number || number.color.a < 0.9f || indicator.GetComponent<CanvasGroup>().alpha < 0.9f)
                return StepResult.Waiting($"countdown at {number.text}");
            return StepResult.Succeeded($"countdown {number.text}, title {title?.text}, still waiting at {BarrierProbe.Client.WaitingAt}");
        }
    }
}
