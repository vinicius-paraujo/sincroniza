using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

public sealed class ChangeCurrencyStep : IStep
{
    private readonly string _field;
    private readonly int _amount;
    public ChangeCurrencyStep(string field, int amount) { _field = field; _amount = amount; }
    public string Description => $"change {_field} by {_amount} through the game";
    public void Start()
    {
        if (_field == "geo")
        {
            if (_amount >= 0) HeroController.instance.AddGeo(_amount); else HeroController.instance.TakeGeo(-_amount);
        }
        else PlayerData.instance.IntAdd(_field, _amount);
    }
    public StepResult Poll() => StepResult.Succeeded($"{_field} is {PlayerData.instance.GetInt(_field)}");
}

public sealed class ExpectPlayerIntStep : IStep
{
    private readonly string _field;
    private readonly int _value;
    private float _since;
    public ExpectPlayerIntStep(string field, int value) { _field = field; _value = value; }
    public string Description => $"expect {_field} = {_value} for one second";
    public void Start() { _since = Time.unscaledTime; }
    public StepResult Poll()
    {
        int value = PlayerData.instance.GetInt(_field);
        if (value != _value) _since = Time.unscaledTime;
        return value == _value && Time.unscaledTime - _since >= 1f
            ? StepResult.Succeeded($"{_field} = {value}") : StepResult.Waiting($"{_field} = {value}");
    }
}

public sealed class ExpectGeoCounterShownStep : IStep
{
    private readonly bool _shown;
    public ExpectGeoCounterShownStep(bool shown) { _shown = shown; }
    public string Description => $"expect the HUD Geo counter {(_shown ? "shown" : "hidden")}";
    public void Start() { }
    public StepResult Poll()
    {
        GeoCounter counter = HeroController.instance?.geoCounter;
        if (counter == null) return StepResult.Waiting("no Geo counter");
        // The game reveals the counter by enabling the coin icon and raising the number's fader.
        bool icon = counter.geoSprite.GetComponent<Renderer>().enabled;
        string fader = counter.geoTextMesh.GetComponent<PlayMakerFSM>()?.ActiveStateName;
        string detail = $"geo {PlayerData.instance.geo}, icon {icon}, number {fader}";
        return (icon && fader == "Upped") == _shown ? StepResult.Succeeded(detail) : StepResult.Waiting(detail);
    }
}
