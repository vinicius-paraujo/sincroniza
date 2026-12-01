using System;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Fights a boss with the player's own attack: the knight walks under it and swings until it dies. Scenarios raise
/// the nail damage so one real swing is enough, which keeps the hit path native without a long fight.
/// </summary>
public sealed class NailFightStep : IStep, IDisposable
{
    private const float Reach = 1.8f;
    private const float AttackHeight = 1.2f;
    private const float SwingHeight = 3f;
    private const float JumpHeight = 7f;
    private const float Interval = 0.45f;
    private readonly string _boss;
    private VirtualPad _pad;
    private float _lastAttack;
    private int _attacks;
    // The body this fight started on. Some bosses switch themselves off when they die, and looking the boss up by
    // name again would then find another object of the same name, such as the scene's own frozen copy.
    private HealthManager _target;
    private bool _found;
    private int _startHp;

    public NailFightStep(string boss) { _boss = boss; }

    public string Description => $"fight {_boss} with native nail attacks";

    public void Start()
    {
        HeroController hero = HeroController.instance;
        hero.RegainControl();
        hero.StartAnimationControl();
        _pad = new VirtualPad(Direction);
    }

    private HealthManager Target()
    {
        // Once found, the body is never looked up again: a destroyed body compares equal to null in Unity.
        if (!_found)
        {
            _target = BarrierProbe.LiveBoss(_boss);
            _found = _target != null;
            if (_found) _startHp = _target.hp;
        }

        return _target;
    }

    private float Offset(HeroController knight)
    {
        HealthManager boss = Target();
        return boss == null ? 0f : boss.transform.position.x - knight.transform.position.x;
    }

    private float Direction(HeroController knight) => Mathf.Abs(Offset(knight)) <= Reach * 0.6f ? 0f : Mathf.Sign(Offset(knight));

    public StepResult Poll()
    {
        bool started = _found;
        HealthManager boss = Target();
        HeroController hero = HeroController.instance;
        // A fight also ends when every player dies, and that proves nothing about defeating the boss.
        if (hero.cState.dead) return StepResult.Failed($"the knight died after {_attacks} swings");
        if (boss == null) return started && _attacks > 0 ? StepResult.Succeeded($"defeated after {_attacks} swings; the body is gone")
            : StepResult.Failed($"{_boss} left the room alive after {_attacks} swings");
        bool switchedOff = !boss.gameObject.activeInHierarchy && boss.hp < _startHp;
        if (boss.isDead || switchedOff) return _attacks > 0 ? StepResult.Succeeded($"defeated after {_attacks} swings")
            : StepResult.Failed($"{_boss} died without a swing");
        _pad.Update(hero);
        float height = boss.transform.position.y - hero.transform.position.y;
        if (height > AttackHeight && height <= JumpHeight && Mathf.Abs(Offset(hero)) <= Reach) _pad.Jump(hero);
        if (Mathf.Abs(Offset(hero)) <= Reach && Mathf.Abs(height) <= SwingHeight && Time.unscaledTime - _lastAttack > Interval && !hero.cState.attacking)
        {
            _lastAttack = Time.unscaledTime;
            _attacks++;
            if (height > AttackHeight)
            {
                hero.Attack(GlobalEnums.AttackDirection.upward);
            }
            else
            {
                _pad.Attack(hero, Offset(hero));
            }
        }

        return StepResult.Waiting($"{_attacks} swings; boss hp {boss.hp}, height {height:F1}, offset {Offset(hero):F1}");
    }

    public void Dispose() { _pad?.Dispose(); _pad = null; }
}
