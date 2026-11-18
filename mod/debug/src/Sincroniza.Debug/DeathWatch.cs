using System;
using System.IO;
using System.Reflection;
using HutongGames.PlayMaker;
using MonoMod.RuntimeDetour;
using UnityEngine;

namespace Sincroniza.Debug;

/// <summary>
/// Records who touches a knight between the start of its native death and the death hook. A death that
/// never reaches GameManager.PlayerDead leaves no trace in the mod's own log otherwise.
/// </summary>
internal static class DeathWatch
{
    private static string s_path;
    private static Hook s_regain, s_reset, s_arena;

    public static void Install()
    {
        if (s_path != null) return;
        s_path = Path.Combine(Path.GetDirectoryName(typeof(DeathWatch).Assembly.Location), "death-watch.log");
        File.WriteAllText(s_path, string.Empty);
        s_regain = new Hook(typeof(HeroController).GetMethod(nameof(HeroController.RegainControl), BindingFlags.Instance | BindingFlags.Public),
            (Action<Action<HeroController>, HeroController>)((original, hero) => { Note(hero, "RegainControl"); original(hero); }));
        s_reset = new Hook(typeof(HeroController).GetMethod(nameof(HeroController.ResetState), BindingFlags.Instance | BindingFlags.Public),
            (Action<Action<HeroController>, HeroController>)((original, hero) => { Note(hero, "ResetState"); original(hero); }));
        Modding.ModHooks.BeforePlayerDeadHook += () => Write("BeforePlayerDead hook fired");
        // Arena controllers are not HKMP entities; their state history explains a premature end.
        s_arena = new Hook(typeof(HutongGames.PlayMaker.FsmState).GetMethod(nameof(HutongGames.PlayMaker.FsmState.OnEnter)),
            (Action<Action<HutongGames.PlayMaker.FsmState>, HutongGames.PlayMaker.FsmState>)((original, state) =>
            {
                if (state.Fsm.GameObjectName == "Battle Scene")
                {
                    FsmInt count = state.Fsm.Variables.GetFsmInt("Battle Enemies");
                    Write($"arena {state.Fsm.GameObject.scene.name} {state.Fsm.Name}: {state.Fsm.ActiveStateName} -> {state.Name}, enemies {count?.Value}, frame {Time.frameCount}");
                }
                original(state);
            }));
    }

    private static void Note(HeroController hero, string call)
    {
        // Only calls on a dead knight matter; the normal flow regains control constantly.
        if (hero.cState.dead) Write($"{call} on a dead knight, layer {hero.gameObject.layer}:\n{Environment.StackTrace}");
    }

    private static void Write(string line) =>
        File.AppendAllText(s_path, $"{DateTime.Now:HH:mm:ss.fff} {line}\n");
}
