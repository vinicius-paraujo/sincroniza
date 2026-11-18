using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Hkmp.Api.Client;
using Modding;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Spectating;
using Sincroniza.Debug.Core;
using Sincroniza.Protocol;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Sets off one way a fight begins, as a player in the room would: standing in its sensor, striking its boss or
    /// finishing its conversation. The sensor is found even on a copy where the object is HKMP's inactive original,
    /// since whether that copy notices the knight there is what the battery asks.
    /// </summary>
    public sealed class TouchStartStep : IStep, IForcedStep
    {
        private const float Settle = 1f;
        private readonly string _how, _target, _fsm, _state, _event;
        private readonly string[] _gates;
        private const float ControlLimit = 20f;
        private float _touched = -1f, _asked = -1f;
        private string _detail;

        public TouchStartStep(string how, string target, string fsm, string state, string evt, string[] gates)
        {
            _how = how; _target = target; _fsm = fsm; _state = state; _event = evt; _gates = gates;
        }

        public string Description => $"set off a start: {_how} {_target}";
        public void Start() { }

        public StepResult Poll()
        {
            if (_asked < 0f) _asked = Time.unscaledTime;
            if (!Game.InControl && _touched < 0f)
            {
                // A knight that never gets control here, such as one carried out of the room, is a result as well.
                return Time.unscaledTime - _asked < ControlLimit ? StepResult.Waiting(Game.Describe())
                    : StepResult.Succeeded("NOT TOUCHED: no control; " + Game.Describe());
            }
            HeroController hero = HeroController.instance;
            if (_touched < 0f)
            {
                // A fight that begins strikes back; the battery is about who can begin it, not about surviving it.
                PlayerData.instance.SetBool("isInvincible", true);
                // A room whose start cannot be found is a result too; the battery goes on to the next room.
                string failure = Touch(hero);
                if (failure != null) return StepResult.Succeeded("NOT TOUCHED: " + failure);
                _touched = Time.unscaledTime;
            }
            return Time.unscaledTime - _touched < Settle
                ? StepResult.Waiting("letting the room notice")
                : StepResult.Succeeded($"{_detail}; knight at {(Vector2)hero.transform.position}, scene host {StartReport.SceneHost}");
        }

        private string Touch(HeroController hero)
        {
            switch (_how)
            {
                case "area":
                    {
                        GameObject area = StartReport.Find(_target);
                        if (area == null) return $"no object '{_target}' in {Game.Scene}; {StartReport.Near(_target)}";
                        Collider2D collider = area.GetComponent<Collider2D>();
                        bool live = collider != null && collider.enabled && area.activeInHierarchy;
                        // An inactive collider has no bounds; its offset from the object still places its middle.
                        Vector3 centre = collider == null ? area.transform.position
                            : live ? collider.bounds.center : area.transform.TransformPoint(collider.offset);
                        centre.z = hero.transform.position.z;
                        // An area can reach below the arena's floor; a player meets it standing between the gates.
                        if (_gates.Length > 0 && WaitGate.Span(_gates) is Rect span) centre.y = span.y + 1f;
                        hero.transform.position = centre;
                        Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
                        if (body != null) body.velocity = Vector2.zero;
                        _detail = $"stood in {Path(area)} (active {area.activeInHierarchy}, collider {(collider == null ? "none" : collider.enabled.ToString())})";
                        return null;
                    }
                case "hit":
                    {
                        HealthManager boss = BarrierProbe.LiveBoss(_target);
                        if (boss == null) return $"no boss '{_target}' in {Game.Scene}";
                        Collider2D box = boss.GetComponent<Collider2D>();
                        Bounds at = box != null && box.enabled && boss.gameObject.activeInHierarchy ? box.bounds : new Bounds(boss.transform.position, Vector3.one);
                        hero.transform.position = new Vector3(at.min.x - 0.8f, at.center.y, hero.transform.position.z);
                        hero.FaceRight();
                        // The controller's own slash, so a copy that only shows the boss sends the hit as a player's would.
                        hero.Attack(GlobalEnums.AttackDirection.normal);
                        _detail = $"struck {Path(boss.gameObject)} (active {boss.gameObject.activeInHierarchy}, hp {boss.hp})";
                        return null;
                    }
                case "event":
                    {
                        PlayMakerFSM machine = BarrierProbe.Machine(_target, _fsm);
                        if (machine == null) return $"no {_target} / {_fsm} in {Game.Scene}";
                        if (_state != null) machine.SetState(_state);
                        if (_event != null) machine.SendEvent(_event);
                        _detail = $"drove {Path(machine.gameObject)} / {_fsm} to {machine.ActiveStateName} (active {machine.gameObject.activeInHierarchy})";
                        return null;
                    }
                case "dream":
                    {
                        // A dream warrior is woken by the dream nail's impact, leaving its own branching to the game.
                        PlayMakerFSM machine = BarrierProbe.Machine(_target, "Conversation Control");
                        if (machine == null) return $"no dream warrior {_target} in {Game.Scene}";
                        string before = machine.ActiveStateName;
                        FSMUtility.SendEventToGameObject(machine.gameObject, "DREAMNAIL", false);
                        _detail = $"dream-nailed {Path(machine.gameObject)} from {before} to {machine.ActiveStateName}";
                        return null;
                    }
                default:
                    return $"unknown way to begin a fight: {_how}";
            }
        }

        private static string Path(GameObject target) =>
            target.transform.parent == null ? target.name : target.transform.parent.name + "/" + target.name;
    }

    /// <summary>
    /// Records whether this copy took the knight as waiting at the fight, then goes on either way, so one room that
    /// fails does not hide the others. The table it writes is the battery's result.
    /// </summary>
    public sealed class RecordStartStep : IStep
    {
        private readonly string _folder, _case, _fight, _expect;
        private readonly float _limit;
        private float _began = -1f, _since = -1f;

        public RecordStartStep(string folder, string caseName, string fight, string expect, float limit)
        {
            _folder = folder; _case = caseName; _fight = fight; _expect = expect; _limit = limit;
        }

        public string Description => $"record whether {_fight} is {_expect} here ({_case})";
        public void Start() { }

        public StepResult Poll()
        {
            if (_began < 0f) _began = Time.unscaledTime;
            bool met = Met();
            if (met)
            {
                if (_since < 0f) _since = Time.unscaledTime;
                if (Time.unscaledTime - _since >= 1f) return Write(true);
            }
            else
            {
                _since = -1f;
            }
            return Time.unscaledTime - _began < _limit ? StepResult.Waiting(StartReport.Describe(_fight)) : Write(false);
        }

        private bool Met()
        {
            if (_expect == "waiting") return BarrierProbe.Client?.WaitingAt == _fight;
            FightStatePacket state = UnityEngine.Object.FindObjectOfType<SpectatorClient>()?.Fight;
            return state?.FightId == _fight && state.Active;
        }

        private StepResult Write(bool passed)
        {
            string detail = StartReport.Describe(_fight);
            Directory.CreateDirectory(_folder);
            string line = string.Join("\t", DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture), _case, _fight, _expect,
                passed ? "PASS" : "FAIL", StartReport.SceneHost.ToString(), detail.Replace('\t', ' '));
            File.AppendAllText(System.IO.Path.Combine(_folder, "start-battery.tsv"), line + Environment.NewLine);
            return StepResult.Succeeded($"{(passed ? "PASS" : "FAIL")}: {detail}");
        }
    }

    internal static class StartReport
    {
        internal static bool SceneHost => HkmpMenu.Find()?.ClientManager?.IsSceneHost == true;

        /// <summary>Whether this copy runs the room's enemies: as scene host, or alone without a session.</summary>
        internal static bool RunsRoom => SceneHost || HkmpMenu.Find()?.Connected != true;

        /// <summary>
        /// "Object" or "Object/Child"; the copy that runs is preferred, then HKMP's copy, then the inactive original.
        /// </summary>
        internal static GameObject Find(string target)
        {
            string[] parts = target.Split('/');
            IOrderedEnumerable<GameObject> owners = Resources.FindObjectsOfTypeAll<GameObject>()
                .Where(candidate => (candidate.name == parts[0] || candidate.name == parts[0] + "(Clone)") && InRoom(candidate))
                .OrderByDescending(candidate => candidate.activeInHierarchy)
                .ThenByDescending(candidate => candidate.name.EndsWith("(Clone)", StringComparison.Ordinal));
            foreach (GameObject owner in owners)
            {
                if (parts.Length == 1) return owner;
                Transform child = owner.GetComponentsInChildren<Transform>(true).FirstOrDefault(item => item.name == parts[1]);
                if (child != null) return child.gameObject;
            }
            return null;
        }

        internal static string Near(string target)
        {
            string name = target.Split('/')[0];
            GameObject owner = Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(candidate => candidate.name.StartsWith(name, StringComparison.Ordinal) && InRoom(candidate));
            if (owner == null) return "nothing by that name";
            IEnumerable<string> areas = owner.GetComponentsInChildren<Collider2D>(true).Where(item => item.isTrigger).Select(item => item.name).Distinct();
            return $"trigger areas under {owner.name}: {string.Join(", ", areas)}";
        }

        private static bool InRoom(GameObject candidate) =>
            candidate.scene.IsValid() && (candidate.scene.name == Game.Scene || candidate.scene.name == Game.Scene + "_boss");

        internal static string Describe(string fightId)
        {
            BarrierClient client = BarrierProbe.Client;
            if (client == null) return "no barrier client";
            FightStarts starts = ReflectionHelper.GetField<BarrierClient, FightStarts>(client, "_starts");
            IEnumerable<string> held = starts.Of(fightId).Select(start =>
                $"{start.FromState} {start.Event}: state {start.Machine.ActiveStateName}, running {start.NativeRunning}, held {start.Hold.IsHeld}");
            FightStatePacket fight = UnityEngine.Object.FindObjectOfType<SpectatorClient>()?.Fight;
            return $"waiting {client.WaitingAt ?? "-"}, fight {fight?.FightId ?? "-"} active {fight?.Active == true}, input {HeroController.instance?.acceptingInput}; starts: {string.Join("; ", held)}";
        }
    }
}

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Brings the knight to where the other player stands. Outside gated arenas a fight begins only once everyone
    /// has come to whoever waits first; this stands in for that walk, which the battery does not test.
    /// </summary>
    public sealed class JoinPeerStep : IStep, IForcedStep
    {
        public string Description => "stand beside the other player";
        public void Start() { }
        public StepResult Poll()
        {
            if (!Game.InGame) return StepResult.Waiting(Game.Describe());
            IClientPlayer peer = HkmpMenu.Find()?.ClientManager?.Players.FirstOrDefault(player => player.IsInLocalScene && player.PlayerObject != null);
            if (peer == null) return StepResult.Waiting("waiting for the other player's body");
            HeroController hero = HeroController.instance;
            Vector3 at = peer.PlayerObject.transform.position;
            hero.transform.position = new Vector3(at.x, at.y, hero.transform.position.z);
            Rigidbody2D body = hero.GetComponent<Rigidbody2D>();
            if (body != null) body.velocity = Vector2.zero;
            return StepResult.Succeeded($"at {(Vector2)hero.transform.position}");
        }
    }
}
