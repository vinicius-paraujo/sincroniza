using System.IO;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    public sealed class SignalStep : IStep
    {
        private readonly string _path;
        private readonly bool _wait;

        public SignalStep(string path, bool wait)
        {
            _path = path;
            _wait = wait;
        }

        public string Description => $"{(_wait ? "wait for" : "write")} signal {Path.GetFileName(_path)}";
        public void Start() { }

        public StepResult Poll()
        {
            if (_wait) return File.Exists(_path) ? StepResult.Succeeded() : StepResult.Waiting(_path);
            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            File.WriteAllText(_path, $"{Game.Describe()}, knight {HeroController.instance?.transform.position}");
            return StepResult.Succeeded();
        }
    }
}
