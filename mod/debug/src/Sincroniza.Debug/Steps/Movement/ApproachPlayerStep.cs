using System;
using System.Linq;
using System.Reflection;
using MonoMod.RuntimeDetour;
using Sincroniza.Client.Barrier;
using Sincroniza.Client.Spectating;
using Sincroniza.Debug.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Debug.Steps
{
    /// <summary>Exercises native horizontal movement, observing the barrier without moving any transform.</summary>
    public sealed class ApproachPlayerStep : IStep, IDisposable
    {
        private Hook _move;
        private Hook _contact;
        private Hook _slash;
        private readonly string _boss;
        private float _started, _lastTime, _released;
        private float _attacked;
        private Vector2 _previous;
        private int _health, _bossHealth, _samples, _contacts, _slashContacts;
        private bool _ready;
        public ApproachPlayerStep(string boss) { _boss = boss; }
        public string Description => "remain distant, then walk to the waiting player without teleporting";
        public void Start() { }
        public StepResult Poll()
        {
            if (!Game.InControl && !_ready) return StepResult.Waiting(Game.Describe());
            var hero = HeroController.instance;
            var peer = HkmpMenu.Find().ClientManager.Players.FirstOrDefault(p => p.IsInLocalScene && p.PlayerObject != null);
            if (peer == null) return StepResult.Waiting("waiting for the remote body");
            var position = (Vector2)hero.transform.position;
            var boss = EnemyObservation.Find(_boss);
            if (boss == null) return StepResult.Waiting("waiting for the boss body");
            var fight = UnityEngine.Object.FindObjectOfType<SpectatorClient>()?.Fight;
            if (!_ready)
            {
                if (PlayerData.instance.GetBool("isInvincible"))
                    return StepResult.Failed("fixture entered with global invincibility enabled");
                if (Mathf.Abs(position.x - peer.PlayerObject.transform.position.x) < 6f)
                    return StepResult.Failed("fixture needs a distant native entrance");
                _ready = true; _started = _lastTime = Time.unscaledTime; _previous = position;
                _health = PlayerData.instance.health;
                _bossHealth = boss.hp;
                _contact = new Hook(typeof(HeroController).GetMethod("TakeDamage"),
                    (Action<Action<HeroController, GameObject, GlobalEnums.CollisionSide, int, int>,
                        HeroController, GameObject, GlobalEnums.CollisionSide, int, int>)Contact);
                _slash = new Hook(typeof(NailSlash).GetMethod("OnTriggerEnter2D", BindingFlags.Instance | BindingFlags.NonPublic),
                    (Action<Action<NailSlash, Collider2D>, NailSlash, Collider2D>)((original, source, target) =>
                    {
                        var health = target?.GetComponentInParent<HealthManager>();
                        if (health != null && (health.name == _boss || health.name == _boss + "(Clone)")) _slashContacts++;
                        original(source, target);
                    }));
                _move = new Hook(typeof(HeroController).GetMethod("Move", BindingFlags.Instance | BindingFlags.NonPublic),
                    (Action<Action<HeroController, float>, HeroController, float>)((original, knight, direction) =>
                    {
                        var target = peer.PlayerObject;
                        var walk = Time.unscaledTime - _started >= 2f && target != null && _released == 0f
                            && (_attacked == 0f || Time.unscaledTime - _attacked > 0.8f);
                        original(knight, walk ? Mathf.Sign(target.transform.position.x - knight.transform.position.x) : 0f);
                    }));
            }
            var elapsed = Time.unscaledTime - _started;
            var jump = Mathf.Abs(position.x - _previous.x);
            if (jump > 12f * (Time.unscaledTime - _lastTime) + 0.5f)
                return StepResult.Failed($"unexpected position jump: {jump:F3}");
            _lastTime = Time.unscaledTime; _previous = position; _samples++;
            if (fight?.Active != true)
            {
                if (PlayerData.instance.health != _health) return StepResult.Failed("damage before fight release");
                if (boss.hp != _bossHealth) return StepResult.Failed($"boss received damage before fight release: {_bossHealth} -> {boss.hp}");
                if (_attacked == 0f && Mathf.Abs(position.x - boss.transform.position.x) < 2.5f)
                {
                    _attacked = Time.unscaledTime;
                    hero.Attack(GlobalEnums.AttackDirection.normal);
                }
                if (elapsed < 2f && (!hero.acceptingInput || BarrierProbe.Client.WaitingAt != null))
                    return StepResult.Failed("room presence confirmed the distant player");
                return StepResult.Waiting($"walking after distant probe; x {position.x:F2}, samples {_samples}");
            }
            if (elapsed < 2f) return StepResult.Failed("fight started before voluntary approach");
            if (_released == 0f) _released = Time.unscaledTime;
            var indicator = UnityEngine.Object.FindObjectOfType<WaitingIndicator>();
            var title = indicator?.GetComponentsInChildren<Text>().FirstOrDefault(t => t.text == "A luta começa" || t.text == "The fight begins");
            if (title == null) return StepResult.Waiting("waiting for the fight-start title");
            if (indicator.GetComponent<CanvasGroup>().alpha < 0.9f) return StepResult.Waiting("waiting for visible start title");
            if (_boss == "Hornet Boss 1" && (_contacts == 0 || _slashContacts == 0))
                return StepResult.Failed($"fixture did not exercise both contact ({_contacts}) and nail collision ({_slashContacts})");
            return StepResult.Succeeded($"{_samples} samples: distant entry stayed free, native walk released the fight, no teleport or pre-release damage, attempted contact {_contacts}, nail collisions {_slashContacts}, title {title.text}");
        }
        private void Contact(Action<HeroController, GameObject, GlobalEnums.CollisionSide, int, int> original, HeroController hero, GameObject source,
            GlobalEnums.CollisionSide side, int damage, int hazard)
        {
            var health = source?.GetComponentInParent<HealthManager>();
            if (health != null && (health.name == _boss || health.name == _boss + "(Clone)")) _contacts++;
            original(hero, source, side, damage, hazard);
        }
        public void Dispose()
        {
            _move?.Dispose(); _move = null;
            _contact?.Dispose(); _contact = null;
            _slash?.Dispose(); _slash = null;
        }
    }
}
