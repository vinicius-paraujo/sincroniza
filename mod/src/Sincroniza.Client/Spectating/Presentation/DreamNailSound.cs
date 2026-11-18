using System.Linq;
using UnityEngine;

namespace Sincroniza.Client.Spectating.Presentation
{
    // The Dream Nail swing, taken from the game's loaded clips at run time and never shipped with the mod.
    public sealed class DreamNailSound
    {
        private const string ClipName = "hero_dream_nail_slash";
        private AudioClip _clip;

        public void Play()
        {
            if (_clip == null) _clip = Resources.FindObjectsOfTypeAll<AudioClip>().FirstOrDefault(clip => clip.name == ClipName);
            var camera = GameCameras.instance != null ? GameCameras.instance.mainCamera : null;
            if (_clip == null || camera == null) return;
            AudioSource.PlayClipAtPoint(_clip, camera.transform.position);
        }
    }
}
