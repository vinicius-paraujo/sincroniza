using System.Linq;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Hands out a bought item the way the shop does once paid: it creates the object of the purchase state's own
/// CreateObject action, such as the mask shard that then runs its pickup. The payment itself is the wallet's and is
/// covered elsewhere; this exercises only what the purchase gives.
/// </summary>
public sealed class SpawnShopItemStep : IStep
{
    private readonly string _state;
    private string _result;
    private bool _failed;

    /// <param name="state">The purchase state of the shop's Confirm Control, such as "Heart Piece".</param>
    public SpawnShopItemStep(string state) { _state = state; }

    public string Description => $"hand out the shop's {_state}";

    public void Start()
    {
        PlayMakerFSM shop = Object.FindObjectsOfType<PlayMakerFSM>(true)
            .FirstOrDefault(fsm => fsm.FsmName == "Confirm Control" && fsm.gameObject.name == "UI List");
        if (shop == null) { Fail($"no shop in {Game.Scene}"); return; }
        if (!shop.Fsm.Preprocessed) shop.Preprocess();
        FsmState state = shop.Fsm.GetState(_state);
        state?.LoadActions();
        GameObject prefab = state?.Actions.OfType<CreateObject>().FirstOrDefault()?.gameObject.Value;
        if (prefab == null) { Fail($"the shop has no item created in {_state}"); return; }
        GameObject item = Object.Instantiate(prefab, HeroController.instance.transform.position, Quaternion.identity);
        _result = $"created {item.name}";
    }

    public StepResult Poll() => _failed ? StepResult.Failed(_result) : StepResult.Succeeded(_result);

    private void Fail(string reason) { _failed = true; _result = reason; }
}
