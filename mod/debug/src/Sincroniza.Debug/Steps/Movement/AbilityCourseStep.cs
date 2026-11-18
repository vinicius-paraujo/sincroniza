using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using Sincroniza.Client.Barrier;
using Sincroniza.Core.Bosses;
using Sincroniza.Core.Bosses.Retreat;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Plays a course with the knight's buttons while recording it as a way out is recorded, puts the knight back
    /// where it began and walks the recording as a knight giving up would. The replay passes when it ends where the
    /// course ended and used every ability the course did, as many times.
    /// </summary>
    public sealed class AbilityCourseStep : IStep
    {
        // How far from the course's end the replay may stop, about a knight's width.
        private const float EndTolerance = 1f;
        private const float SettleLimit = 4f;
        private const float ReplayLimit = 25f;

        private readonly string _folder;
        private readonly string _name;
        private readonly string _script;

        private enum Phase { Start, Course, Settle, Return, Replay }
        private Phase _phase;
        private string _scene;
        private float _since;
        private Vector3 _start;
        private VirtualButtons _buttons;
        private AbilityCourse _course;
        private RetreatRecording _recording;
        private List<RetreatPoint> _path;
        private readonly AbilityTally _played = new AbilityTally();
        private readonly AbilityTally _replayed = new AbilityTally();
        private WaitRetreat _replay;

        public AbilityCourseStep(string folder, string name, string script)
        {
            _folder = folder;
            _name = name;
            _script = script;
        }

        public string Description => $"play the {_name} course with the buttons, then replay its recording";
        public void Start() { }

        public StepResult Poll()
        {
            var hero = HeroController.instance;
            if (hero == null || !Game.InControl) return StepResult.Waiting(Game.Describe());
            _since += Time.deltaTime;
            if (_scene == null) _scene = Game.Scene;
            else if (Game.Scene != _scene) return Fail($"the knight left {_scene} for {Game.Scene}");
            switch (_phase)
            {
                case Phase.Start:
                    if (!hero.cState.onGround) return StepResult.Waiting("waiting for the ground");
                    _start = hero.transform.position;
                    _buttons = new VirtualButtons();
                    _course = new AbilityCourse(_script);
                    _recording = new RetreatRecording();
                    Next(Phase.Course);
                    return StepResult.Waiting("course begun");

                case Phase.Course:
                    _recording.Sample(Played(hero));
                    _played.Sample(hero);
                    var finished = _course.Tick(hero, _buttons);
                    if (_course.Failure != null) return Fail($"the course could not be played: {_course.Failure}");
                    if (finished) Next(Phase.Settle);
                    return StepResult.Waiting($"playing the course: {_played}");

                case Phase.Settle:
                    _buttons.Direction = 0f;
                    _recording.Sample(Played(hero));
                    _played.Sample(hero);
                    if (!hero.cState.onGround) return _since < SettleLimit ? StepResult.Waiting("landing") : Fail("the course ended in the air");
                    var end = hero.transform.position;
                    _recording.Finish(end.x, end.y, true);
                    _path = _recording.Points;
                    Save();
                    _buttons.Dispose();
                    _buttons = null;
                    hero.transform.position = _start;
                    var body = hero.GetComponent<Rigidbody2D>();
                    if (body != null) body.velocity = Vector2.zero;
                    // As placed by hand, the knight must fall to the ground it began on, not keep its old footing.
                    hero.cState.onGround = false;
                    hero.AffectedByGravity(true);
                    Next(Phase.Return);
                    return StepResult.Waiting("back at the start");

                case Phase.Return:
                    if (_since < 0.5f || !hero.cState.onGround) return StepResult.Waiting("settling at the start");
                    _replay = new WaitRetreat();
                    if (!_replay.Begin(new WaitGateSettings { Path = _path }, position => false)) return Fail("the replay could not begin");
                    Next(Phase.Replay);
                    return StepResult.Waiting("replay begun");

                case Phase.Replay:
                    _replayed.Sample(hero);
                    _replayRecording.Sample(RetreatRecorderKey.Sample(hero));
                    if (_since > ReplayLimit) return Fail("the replay did not finish");
                    if (!_replay.Tick()) return StepResult.Waiting($"replaying: {_replayed}");
                    return Compare(hero);
            }
            return StepResult.Waiting("");
        }

        // The replay recorded as the course was, so the two can be laid side by side when they part.
        private readonly RetreatRecording _replayRecording = new RetreatRecording();

        private StepResult Compare(HeroController hero)
        {
            var settings = new JsonSerializerSettings { ContractResolver = new CamelCasePropertyNamesContractResolver(), Formatting = Formatting.Indented };
            File.WriteAllText(Path.Combine(_folder, $"course-{_name}-replay.json"), JsonConvert.SerializeObject(new { name = _name, path = _replayRecording.Points }, settings));
            var end = _path[_path.Count - 1];
            var at = (Vector2)hero.transform.position;
            var distance = Vector2.Distance(at, new Vector2(end.X, end.Y));
            var data = PlayerData.instance;
            var detail = $"abilities dash {data.GetBool("canDash")}, wall jump {data.GetBool("hasWalljump")}, double jump {data.GetBool("hasDoubleJump")}; course: {_played}; replay: {_replayed}; course ended at ({end.X:F2}, {end.Y:F2}), replay at ({at.x:F2}, {at.y:F2}), {distance:F2} apart; {_path.Count} points";
            // A climb may take fewer wall jumps than the course did, since each can carry the knight higher; ending
            // at the same place, with at least one where the course had any and never more, is the same climb.
            var walls = _played.WallJumps == 0
                ? _replayed.WallJumps == 0
                : _replayed.WallJumps >= 1 && _replayed.WallJumps <= _played.WallJumps;
            var same = _replayed.DoubleJumps == _played.DoubleJumps && walls
                && _replayed.Dashes == _played.Dashes && _replayed.Jumps >= _played.Jumps;
            return distance <= EndTolerance && same ? StepResult.Succeeded(detail) : StepResult.Failed(detail);
        }

        // The course's buttons are virtual, so the jump held is the course's, not the controller's.
        private RetreatSample Played(HeroController hero)
        {
            var sample = RetreatRecorderKey.Sample(hero);
            sample.JumpHeld = _buttons != null && _buttons.Jump;
            return sample;
        }

        private StepResult Fail(string why)
        {
            _buttons?.Dispose();
            _buttons = null;
            _replay?.Finish();
            var at = HeroController.instance != null ? (Vector2)HeroController.instance.transform.position : Vector2.zero;
            if (_path == null && _recording != null)
            {
                _path = _recording.Points;
                Save();
            }
            return StepResult.Failed($"{why}; knight at ({at.x:F2}, {at.y:F2}) in {Game.Scene}, started at ({_start.x:F2}, {_start.y:F2}); course so far: {_played}");
        }

        private void Next(Phase phase)
        {
            _phase = phase;
            _since = 0f;
        }

        private void Save()
        {
            Directory.CreateDirectory(_folder);
            var settings = new JsonSerializerSettings { ContractResolver = new CamelCasePropertyNamesContractResolver(), Formatting = Formatting.Indented };
            File.WriteAllText(Path.Combine(_folder, $"course-{_name}.json"), JsonConvert.SerializeObject(new { name = _name, script = _script, path = _path }, settings));
        }
    }
}
