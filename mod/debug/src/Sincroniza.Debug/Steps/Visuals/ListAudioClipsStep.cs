using System;
using System.Linq;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    // Lists the audio clips loaded in memory whose names contain a word, to find a game sound to reuse.
    public sealed class ListAudioClipsStep : IStep
    {
        private readonly string _contains;

        public ListAudioClipsStep(string contains)
        {
            _contains = contains;
        }

        public string Description => $"list audio clips containing '{_contains}'";

        public void Start() { }

        public StepResult Poll()
        {
            var names = Resources.FindObjectsOfTypeAll<AudioClip>()
                .Select(clip => clip.name)
                .Where(name => name.IndexOf(_contains, StringComparison.OrdinalIgnoreCase) >= 0)
                .Distinct().OrderBy(name => name);
            return StepResult.Succeeded(string.Join(", ", names));
        }
    }
}
