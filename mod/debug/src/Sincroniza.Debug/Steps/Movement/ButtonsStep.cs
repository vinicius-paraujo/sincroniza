using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Plays a course with the knight's buttons, as a player would, and reports where it ended and how high it got.
    /// Unlike the ability course it does not replay the recording, so a test can simply move the knight with its own
    /// abilities, such as up through a hole in the floor.
    /// </summary>
    public sealed class ButtonsStep : IStep
    {
        private const float Limit = 15f;
        private readonly string _script;
        private AbilityCourse _course;
        private VirtualButtons _buttons;
        private float _since, _top = float.MinValue;
        private Vector2 _topAt;

        public ButtonsStep(string script) { _script = script; }

        public string Description => $"press the buttons: {_script}";
        public void Start() { }

        public StepResult Poll()
        {
            var hero = HeroController.instance;
            if (hero == null || !Game.InControl) return StepResult.Waiting(Game.Describe());
            _since += Time.deltaTime;
            if (_course == null)
            {
                _course = new AbilityCourse(_script);
                _buttons = new VirtualButtons();
            }
            var position = (Vector2)hero.transform.position;
            if (position.y > _top) { _top = position.y; _topAt = position; }
            var finished = _course.Tick(hero, _buttons);
            if (_course.Failure != null) return Finish(StepResult.Failed($"the course could not be played: {_course.Failure}"));
            if (!finished && _since < Limit) return StepResult.Waiting("pressing");
            Modding.Logger.Log($"[Sincroniza Debug] Buttons \"{_script}\" ended at {position}, grounded {hero.cState.onGround}.");
            return Finish(StepResult.Succeeded($"ended at {position}, grounded {hero.cState.onGround}; highest at {_topAt}"));
        }

        private StepResult Finish(StepResult result)
        {
            _buttons?.Dispose();
            _buttons = null;
            return result;
        }
    }
}
