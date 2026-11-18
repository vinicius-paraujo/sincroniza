using System.Collections.Generic;
using Hkmp.Api.Client;
using UnityEngine;

namespace Sincroniza.Client.Spectating.Presentation
{
    // While spectating, the screen shows only the fight: the HUD slides out and HKMP's name tags are hidden.
    public sealed class SpectatorScreenClutter
    {
        private const string HudFsm = "Slide Out";
        private const string NameTag = "Username";

        private readonly IClientManager _manager;
        private readonly List<GameObject> _hiddenTags = new List<GameObject>();
        private bool _hidden;

        public SpectatorScreenClutter(IClientManager manager)
        {
            _manager = manager;
        }

        public void Hide()
        {
            if (!_hidden) SendHud("OUT");
            _hidden = true;
            Keep();
        }

        public void Restore()
        {
            if (!_hidden) return;
            _hidden = false;
            SendHud("IN");
            foreach (var tag in _hiddenTags) if (tag != null) tag.SetActive(true);
            _hiddenTags.Clear();
        }

        // Players can enter the room while spectating, so new name tags are hidden as they appear.
        public void Keep()
        {
            if (!_hidden) return;
            HideTag(HeroController.instance?.gameObject);
            foreach (var player in _manager.Players) HideTag(player.PlayerContainer);
        }

        private void HideTag(GameObject owner)
        {
            if (owner == null) return;
            var tag = Find(owner.transform, NameTag);
            if (tag == null || !tag.activeSelf) return;
            tag.SetActive(false);
            _hiddenTags.Add(tag);
        }

        private static GameObject Find(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child.gameObject;
                var found = Find(child, name);
                if (found != null) return found;
            }

            return null;
        }

        private static void SendHud(string fsmEvent)
        {
            var hud = GameCameras.instance != null ? GameCameras.instance.hudCanvas : null;
            if (hud == null) return;
            foreach (var fsm in hud.GetComponents<PlayMakerFSM>())
            {
                if (fsm.FsmName == HudFsm) fsm.SendEvent(fsmEvent);
            }
        }
    }
}
