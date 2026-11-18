using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HutongGames.PlayMaker;
using Sincroniza.Core.Bosses;
using UnityEngine;

namespace Sincroniza.Client.Bosses.Targeting
{
    /// <summary>
    /// Describes the aim of an enemy outside the boss catalog, so it chases the nearest player instead of the
    /// scene host's knight only.
    /// </summary>
    /// <remarks>
    /// Ordinary enemies keep the knight in a variable named after it and read it in many states. Choosing on every
    /// state entry lets the enemy turn to whoever is nearest at its next move, without a per-enemy description.
    /// </remarks>
    public static class OrdinaryEnemyTarget
    {
        private static readonly string[] HeroNames = { "Hero", "Knight", "Target", "Player", "Hero Obj", "Hero Object" };

        /// <summary>The aim of this machine, or null when it is not an enemy that chases the knight.</summary>
        public static BossTarget Describe(PlayMakerFSM fsm)
        {
            // Projectiles hurt the knight without having health. One aimed by an enemy that now chases the nearest
            // player must aim at that player too, or a boomerang waits to reach a knight it was never thrown at.
            if (fsm.GetComponent<HealthManager>() == null && fsm.GetComponent<DamageHero>() == null) return null;
            if (!fsm.Fsm.Preprocessed) fsm.Preprocess();
            // Many enemies read the knight through a global variable, which is not among the machine's own, so the
            // names are taken from what the actions actually reference.
            var variables = fsm.Fsm.States.SelectMany(state => state.Actions).SelectMany(ReferencedNames)
                .Concat(fsm.FsmVariables.GameObjectVariables.Select(variable => variable.Name))
                .Where(name => HeroNames.Any(hero => string.Equals(hero, name, StringComparison.OrdinalIgnoreCase)))
                .Distinct()
                .ToList();
            if (variables.Count == 0) return null;
            return new BossTarget
            {
                Object = fsm.gameObject.name,
                Fsm = fsm.FsmName,
                Variables = variables,
                SelectStates = fsm.Fsm.States.Select(state => state.Name).ToList(),
            };
        }

        private static IEnumerable<string> ReferencedNames(FsmStateAction action)
        {
            foreach (var field in action.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                var value = field.GetValue(action);
                if (value is FsmGameObject variable && !string.IsNullOrEmpty(variable.Name)) yield return variable.Name;
                else if (value is FsmOwnerDefault owner && owner.OwnerOption == OwnerDefaultOption.SpecifyGameObject
                    && owner.GameObject != null && !string.IsNullOrEmpty(owner.GameObject.Name)) yield return owner.GameObject.Name;
            }
        }
    }
}
