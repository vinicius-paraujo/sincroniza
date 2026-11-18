using System;
using System.Linq;
using Hkmp.Api.Client;
using Hkmp.Api.Client.Networking;
using HutongGames.PlayMaker;
using MonoMod.RuntimeDetour;
using Sincroniza.Client.Session;
using Sincroniza.Core.Bosses.Fights;
using Sincroniza.Core.Logging;
using Sincroniza.Protocol;
using UnityEngine;
using UnitySceneManager = UnityEngine.SceneManagement.SceneManager;

namespace Sincroniza.Client.Bosses.Fights
{
    /// <summary>
    /// The false spell the Soul Master leaves after its first form exists in each game apart, while the floor it
    /// breaks belongs to the room host. A knight that takes it alone falls only if it is the host, and the second
    /// form waits for the host's knight. Each taking is announced, and every other game takes its own spell too.
    /// </summary>
    public sealed class SoulMasterDescent
    {
        private const string Spell = "Quake Fake";
        private const string SpellTaken = "Get";
        private static readonly string[] SpellTakenStates = { "Check Superdashing", "State 1", "Get" };
        private const string SpellTake = "State 1";
        private const string Window = "mage_window";
        private const string WindowBreak = "MAGE WINDOW BREAK";
        private const string SecondForm = "Mage Lord Phase2";
        private const string SecondFormMachine = "Mage Lord 2";
        private const string SecondFormStart = "PHASE 2";

        private readonly IClientAddonNetworkSender<PacketId> _sender;
        private readonly IClientManager _manager;
        private readonly CombatPlayers _combat;
        private readonly ILog _log;
        private bool _following;
        private Hook _enterHook;

        public SoulMasterDescent(IClientAddonNetworkSender<PacketId> sender, IClientAddonNetworkReceiver<PacketId> receiver,
            IClientManager manager, CombatPlayers combat, ILog log)
        {
            _sender = sender; _manager = manager; _combat = combat; _log = log;
            receiver.RegisterPacketHandler<FalseSpellPacket>(PacketId.FalseSpell, Received);
        }

        public void Register()
        {
            try
            {
                _enterHook = new Hook(typeof(FsmState).GetMethod(nameof(FsmState.OnEnter)),
                    (Action<Action<FsmState>, FsmState>)OnEnter);
            }
            catch (Exception e)
            {
                _log.Error($"Soul Master descent watch unavailable: {e}");
            }
        }

        private void OnEnter(Action<FsmState> original, FsmState state)
        {
            original(state);
            try
            {
                if (state.Name != SpellTaken || state.Fsm.Name != Spell || state.Fsm.GameObject?.name != Spell) return;
                // A spell taken because another player took theirs is not announced again.
                if (_following) { _following = false; return; }
                var scene = UnitySceneManager.GetActiveScene().name;
                _log.Info($"False spell taken in {scene}; announcing it to the room.");
                _sender.SendSingleData(PacketId.FalseSpell, new FalseSpellPacket { Scene = scene });
            }
            catch (Exception e)
            {
                _log.Error($"False spell announcement failed: {e}");
            }
        }

        private void Received(FalseSpellPacket packet)
        {
            try
            {
                var inRoom = UnitySceneManager.GetActiveScene().name == packet.Scene;
                var spell = Machine(Spell, Spell);
                var taken = spell == null || SpellTakenStates.Contains(spell.ActiveStateName);
                if (FalseSpellRule.TakesSpell(inRoom, _combat.Spectating, taken))
                {
                    _log.Info($"Player {packet.Player} took the false spell; taking this knight's too (shown here: {spell.gameObject.activeInHierarchy}).");
                    _following = true;
                    // In a game that does not host the room the spell may never show up; the knight takes it all the same.
                    spell.transform.parent?.gameObject.SetActive(true);
                    spell.gameObject.SetActive(true);
                    GameManager.instance.StartCoroutine(Take(spell));
                }
                else if (inRoom)
                {
                    _log.Info($"Player {packet.Player} took the false spell; this knight does not follow (spectating {_combat.Spectating}, spell {spell?.ActiveStateName ?? "missing"}).");
                }

                if (FalseSpellRule.StartsSecondForm(inRoom, _combat.Spectating, _manager.IsSceneHost))
                {
                    _log.Info($"Player {packet.Player} took the false spell while this room host watches; breaking the floor and starting the second form.");
                    Machine(Window, "Break")?.SendEvent(WindowBreak);
                    Machine(SecondForm, SecondFormMachine)?.SendEvent(SecondFormStart);
                }
            }
            catch (Exception e)
            {
                _log.Error($"Following the false spell failed: {e}");
            }
        }

        // A machine switched on this frame starts on the next one and would overwrite a state set before it.
        private static System.Collections.IEnumerator Take(PlayMakerFSM spell)
        {
            yield return null;
            if (spell != null) spell.SetState(SpellTake);
        }

        private static PlayMakerFSM Machine(string obj, string fsm) => Resources.FindObjectsOfTypeAll<PlayMakerFSM>()
            .FirstOrDefault(candidate => candidate.gameObject.scene.IsValid() && candidate.gameObject.name == obj && candidate.FsmName == fsm);
    }
}
