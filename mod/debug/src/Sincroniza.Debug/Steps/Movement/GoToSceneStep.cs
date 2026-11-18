using Sincroniza.Debug.Core;
using System.Linq;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Moves the knight to a room through one of its gates, as a normal room transition would,
    /// and waits until the room is loaded. A spectator's knight never regains control, so control
    /// is not part of the condition.
    /// </summary>
    public sealed class GoToSceneStep : IStep
    {
        private readonly string _scene;
        private readonly string _gate;
        private readonly string _anchor;
        private readonly string _from;
        private float _readySince;

        public GoToSceneStep(string scene, string gate, string anchor = null, string from = null)
        {
            _scene = scene;
            _gate = gate;
            _anchor = anchor;
            _from = from;
        }

        public string Description => $"go to {_scene} through {_gate}";

        public void Start()
        {
            // Some rooms load their boss only for a knight that walked in through a given passage of the room
            // before; the passage is what the game remembers of the walk.
            if (_from != null) TransitionPoint.lastEntered = _from;
            GameManager.instance.BeginSceneTransition(new GameManager.SceneLoadInfo
            {
                SceneName = _scene,
                EntryGateName = _gate,
                EntryDelay = 0f,
                WaitForSceneTransitionCameraFade = true,
                Visualization = GameManager.SceneLoadVisualizations.Default,
            });
        }

        public StepResult Poll()
        {
            if (!Game.InGame || Game.Scene != _scene) return StepResult.Waiting(Game.Describe());
            if (_anchor != null)
            {
                if (!Game.InControl) { _readySince = 0f; return StepResult.Waiting(Game.Describe()); }
                if (_readySince == 0f) _readySince = UnityEngine.Time.unscaledTime;
                if (UnityEngine.Time.unscaledTime - _readySince < 0.25f) return StepResult.Waiting("waiting for stable entry control");
                var anchor = UnityEngine.GameObject.Find(_anchor)
                    ?? UnityEngine.Object.FindObjectsOfType<UnityEngine.Transform>(true)
                        .Where(item => item.gameObject.scene.name == _scene || item.gameObject.scene.name == _scene + "_boss")
                        .FirstOrDefault(item => item.name == _anchor)?.gameObject;
                if (anchor == null) return StepResult.Waiting("waiting for scene anchor " + _anchor);
                // A gate at the edge of a room can lead straight out while the next step waits for scene ownership.
                var hero = HeroController.instance;
                var area = anchor.GetComponent<UnityEngine.Collider2D>();
                hero.transform.position = area != null ? area.bounds.center : anchor.transform.position;
                hero.GetComponent<UnityEngine.Rigidbody2D>().velocity = UnityEngine.Vector2.zero;
            }
            return StepResult.Succeeded();
        }
    }
}
