using System.Globalization;
using System.IO;
using Hkmp.Api.Client;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    public sealed class TraceBenchSeatsStep : IStep
    {
        private readonly string _folder;
        private readonly bool _ignoreInput;
        public TraceBenchSeatsStep(string folder, bool ignoreInput) { _folder = folder; _ignoreInput = ignoreInput; }
        public string Description => "trace bench positions and animation throughout the scenario";
        public void Start()
        {
            Directory.CreateDirectory(_folder);
            var host = new GameObject("Debug Bench Seat Trace");
            UnityEngine.Object.DontDestroyOnLoad(host);
            host.AddComponent<BenchSeatTrace>().Begin(Path.Combine(_folder, "bench-seats.csv"), _ignoreInput);
        }
        public StepResult Poll() => StepResult.Succeeded();
    }

    public sealed class BenchSeatTrace : MonoBehaviour
    {
        private StreamWriter _writer;
        private PlayMakerFSM _bench;
        private IClientManager _manager;
        private float _next;
        private bool _ignoreInput;
        private bool _inputCaptured;
        private bool _inputWasEnabled;
        public void Begin(string path, bool ignoreInput)
        {
            _ignoreInput = ignoreInput;
            _writer = new StreamWriter(path) { AutoFlush = true };
            _manager = HkmpMenu.Find().ClientManager;
            _writer.WriteLine("time,scene,state,clip,x,y,benchX,adjustX,atBench,player");
        }
        private void LateUpdate()
        {
            // Automated seat events must not compete with keys pressed while another window is in use.
            var input = InputHandler.Instance;
            if (_ignoreInput && input?.inputActions != null)
            {
                if (!_inputCaptured) { _inputWasEnabled = input.inputActions.Enabled; _inputCaptured = true; }
                input.inputActions.Enabled = false;
            }
            if (_writer == null || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.02f;
            var hero = HeroController.instance;
            if (hero == null) return;
            if (_bench == null) _bench = Bench.Fsm();
            var bench = _bench;
            if (bench == null) return;
            var position = hero.transform.position;
            var clip = hero.GetComponent<tk2dSpriteAnimator>().CurrentClip?.name;
            var adjust = bench.FsmVariables.FindFsmVector3("Adjust Vector")?.Value.x;
            _writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:F3},{1},{2},{3},{4:F4},{5:F4},{6:F4},{7:F4},{8},local",
                Time.unscaledTime, Game.Scene, bench.ActiveStateName, clip, position.x, position.y,
                bench.transform.position.x, adjust, PlayerData.instance.atBench));
            foreach (var player in _manager.Players)
            {
                if (!player.IsInLocalScene || player.PlayerObject == null) continue;
                position = player.PlayerObject.transform.position;
                _writer.WriteLine(string.Format(CultureInfo.InvariantCulture, "{0:F3},{1},remote,,{2:F4},{3:F4},{4:F4},,,{5}",
                    Time.unscaledTime, Game.Scene, position.x, position.y, bench.transform.position.x, player.Username));
            }
        }
        private void OnDestroy()
        {
            ReleaseInput();
            _writer?.Dispose(); _writer = null;
        }
        public void ReleaseInput()
        {
            _ignoreInput = false;
            var actions = InputHandler.Instance?.inputActions;
            if (_inputCaptured && actions != null) actions.Enabled = _inputWasEnabled;
            _inputCaptured = false;
        }
        private void OnApplicationQuit() => OnDestroy();
    }
}
