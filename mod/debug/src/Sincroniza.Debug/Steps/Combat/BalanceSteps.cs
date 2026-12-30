using System;
using System.Globalization;
using System.Linq;
using Hkmp.Api.Client;
using Sincroniza.Core.Difficulty;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Checks for how many players the damage recorded since recordDamage was divided. Unlike the exact replay of
/// expectDamageShare, it can run in the middle of a fight, when a fraction of an earlier hit may still be carried:
/// the total may then be off by less than one, and enough damage is required to tell the numbers of players apart.
/// </summary>
public sealed class ExpectBalancedForStep : IStep
{
    private const int EnoughDamage = 20;
    private readonly int _players;
    public ExpectBalancedForStep(int players) { _players = players; }
    public string Description => $"expect the recorded damage balanced for {_players} player(s)";
    public void Start() { }

    public StepResult Poll()
    {
        int raw = DamageLedger.Entries.Sum(entry => entry.Raw);
        int lost = DamageLedger.Entries.Sum(entry => entry.Lost);
        if (raw < EnoughDamage) return StepResult.Failed($"only {raw} damage recorded");
        var curve = new LogarithmicCurve(1);
        var fitting = Enumerable.Range(1, 5).Where(players => Math.Abs(lost - raw / curve.Factor(players)) <= 1.0).ToList();
        string text = string.Format(CultureInfo.InvariantCulture, "{0} hits, {1} raw, {2} lost, {3:0.0} expected; fits {4} player(s)",
            DamageLedger.Entries.Count, raw, lost, raw / curve.Factor(_players), string.Join(" or ", fitting));
        return fitting.Contains(_players) ? StepResult.Succeeded(text) : StepResult.Failed(text);
    }
}

/// <summary>Presses the host's options in the menu until they are as asked, and checks what reached the settings.</summary>
public sealed class ChooseHostingStep : IStep
{
    private readonly bool _byRoom;
    private readonly bool _pvp;
    public ChooseHostingStep(bool byRoom, bool pvp) { _byRoom = byRoom; _pvp = pvp; }
    public string Description => $"choose {(_byRoom ? "room only" : "global")} and PvP {(_pvp ? "on" : "off")} in the menu";
    public void Start() { }

    public StepResult Poll()
    {
        var menu = HkmpMenu.Find();
        string before = Describe(menu);
        menu.Preview(_byRoom ? "room" : "global");
        if (menu.HostChoice("IsPvpEnabled") != _pvp) menu.Preview("pvp");
        string text = $"{before} -> {Describe(menu)}";
        return menu.HostChoice("BalanceFightsByRoom") == _byRoom && menu.HostChoice("IsPvpEnabled") == _pvp
            ? StepResult.Succeeded(text) : StepResult.Failed(text);
    }

    private static string Describe(HkmpMenu menu) =>
        $"room only {menu.HostChoice("BalanceFightsByRoom")}, PvP {menu.HostChoice("IsPvpEnabled")}";
}

/// <summary>Swings the knight's own nail beside the other player for a few seconds.</summary>
public sealed class StrikePlayerStep : IStep, IForcedStep
{
    private readonly float _seconds;
    private float _started, _last;
    private int _swings;
    public StrikePlayerStep(float seconds) { _seconds = seconds; }
    public string Description => $"swing the nail at the other player for {_seconds} s";
    public void Start() => _started = _last = Time.unscaledTime;

    public StepResult Poll()
    {
        IClientPlayer peer = HkmpMenu.Find().ClientManager.Players.FirstOrDefault(player => player.IsInLocalScene && player.PlayerObject != null);
        if (peer == null) return StepResult.Waiting("waiting for the other player's body");
        if (Time.unscaledTime - _started > _seconds)
            return _swings > 0 ? StepResult.Succeeded($"{_swings} swings") : StepResult.Failed("no swing");
        HeroController hero = HeroController.instance;
        if (Time.unscaledTime - _last < 0.6f || hero.cState.attacking) return StepResult.Waiting($"{_swings} swings");
        Vector3 target = peer.PlayerObject.transform.position;
        hero.transform.position = new Vector3(target.x - 1.5f, target.y, hero.transform.position.z);
        hero.FaceRight();
        hero.Attack(GlobalEnums.AttackDirection.normal);
        _last = Time.unscaledTime;
        _swings++;
        return StepResult.Waiting($"{_swings} swings");
    }
}

/// <summary>Watches the knight's health while another player strikes it.</summary>
public sealed class ExpectHurtStep : IStep
{
    private readonly bool _hurt;
    private readonly float _seconds;
    private float _started;
    private int _before;
    public ExpectHurtStep(bool hurt, float seconds) { _hurt = hurt; _seconds = seconds; }
    public string Description => $"expect the knight {(_hurt ? "to be hurt" : "not to be hurt")} within {_seconds} s";

    public void Start()
    {
        _started = Time.unscaledTime;
        _before = PlayerData.instance.health;
    }

    public StepResult Poll()
    {
        string text = $"health {_before} -> {PlayerData.instance.health}, invincible {PlayerData.instance.GetBool("isInvincible")}";
        if (PlayerData.instance.health < _before) return _hurt ? StepResult.Succeeded(text) : StepResult.Failed(text);
        if (Time.unscaledTime - _started < _seconds) return StepResult.Waiting(text);
        return _hurt ? StepResult.Failed(text) : StepResult.Succeeded(text);
    }
}
