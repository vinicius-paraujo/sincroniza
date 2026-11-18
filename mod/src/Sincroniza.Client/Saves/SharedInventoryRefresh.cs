using Modding;
using Sincroniza.Core.Logging;
using UnityEngine;

namespace Sincroniza.Client.Saves
{
    // HKMP writes another player's progress straight into PlayerData, skipping what the game does around a
    // pickup. This repeats those side effects for the values the game derives or caches elsewhere.
    public sealed class SharedInventoryRefresh : MonoBehaviour
    {
        private ILog _log;
        private int _maxHealthBase;
        private int _reserveMax;
        private int _nailDamage;
        private bool _known;

        public static void Attach(ILog log)
        {
            var host = new GameObject("Sincroniza Shared Inventory");
            DontDestroyOnLoad(host);
            var refresh = host.AddComponent<SharedInventoryRefresh>();
            refresh._log = log;
            // A save can also arrive from HKMP's host, so the first frame in game takes the values as they are.
            ModHooks.AfterSavegameLoadHook += _ => refresh._known = false;
            ModHooks.NewGameHook += () => refresh._known = false;
            // The game's own writes pass through this hook; HKMP's writes from the network do not.
            ModHooks.SetPlayerIntHook += refresh.LocalWrite;
        }

        private int LocalWrite(string name, int value)
        {
            if (name == nameof(PlayerData.maxHealthBase)) _maxHealthBase = value;
            else if (name == nameof(PlayerData.MPReserveMax)) _reserveMax = value;
            else if (name == nameof(PlayerData.nailDamage)) _nailDamage = value;
            return value;
        }

        private void Remember(PlayerData data)
        {
            _known = true;
            _maxHealthBase = data.maxHealthBase;
            _reserveMax = data.MPReserveMax;
            _nailDamage = data.nailDamage;
        }

        // Three field reads per frame; anything that changed here came from another player.
        private void Update()
        {
            var data = PlayerData.instance;
            if (data == null || HeroController.instance == null)
            {
                _known = false;
                return;
            }

            if (!_known)
            {
                Remember(data);
                return;
            }

            if (data.maxHealthBase != _maxHealthBase)
            {
                // Fragile Heart is equipped per player, so the new masks are added to this player's own total.
                var added = data.maxHealthBase - _maxHealthBase;
                data.maxHealth += added;
                data.health = Mathf.Clamp(data.health + added, 1, data.maxHealth);
                Changed("maxHealthBase", _maxHealthBase, data.maxHealthBase, "MAX HP UP");
                _maxHealthBase = data.maxHealthBase;
            }

            if (data.MPReserveMax != _reserveMax)
            {
                Changed("MPReserveMax", _reserveMax, data.MPReserveMax, "NEW SOUL ORB");
                _reserveMax = data.MPReserveMax;
            }

            if (data.nailDamage != _nailDamage)
            {
                Changed("nailDamage", _nailDamage, data.nailDamage, "UPDATE NAIL DAMAGE");
                _nailDamage = data.nailDamage;
            }
        }

        private void Changed(string name, int before, int after, string refreshEvent)
        {
            PlayMakerFSM.BroadcastEvent(refreshEvent);
            _log.Info($"Shared {name} changed from {before} to {after}; refreshed this player's copy.");
        }
    }
}
