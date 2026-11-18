using System.Collections.Generic;

namespace Sincroniza.Debug.Core.Tests
{
    /// <summary>
    /// A step that returns a scripted sequence of results, one per poll, and then keeps the last one.
    /// </summary>
    internal sealed class FakeStep : IStep
    {
        private readonly Queue<StepResult> _results;
        private StepResult _last = StepResult.Running;

        public FakeStep(string description, params StepResult[] results)
        {
            Description = description;
            _results = new Queue<StepResult>(results);
        }

        public string Description { get; }
        public int Starts { get; private set; }

        public void Start() => Starts++;

        public StepResult Poll()
        {
            if (_results.Count > 0)
            {
                _last = _results.Dequeue();
            }

            return _last;
        }
    }
}
