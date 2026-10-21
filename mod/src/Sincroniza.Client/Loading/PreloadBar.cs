using System;
using System.Reflection;
using UnityEngine;

namespace Sincroniza.Client.Loading {
    /// <summary>
    /// Reads the Modding API's preload bar, which is internal to the API and so reached by reflection.
    /// Any change in the API makes <see cref="TryFind"/> return null, and the API's own bar stays as it is.
    /// </summary>
    public sealed class PreloadBar {
        private const string TypeName = "Modding.ProgressBar";

        private readonly Component _bar;
        private readonly PropertyInfo _progress;

        private PreloadBar(Component bar, PropertyInfo progress) {
            _bar = bar;
            _progress = progress;
        }

        /// <summary>False once the API destroys the bar at the end of the preload.</summary>
        public bool Alive => _bar != null;

        /// <summary>The progress the API commanded, from 0 to 1.</summary>
        public float Progress => Alive ? (float) _progress.GetValue(_bar, null) : 1f;

        /// <summary>The type of the API's bar, or null when this API version has no bar the screen can read.</summary>
        public static Type ReadableType() {
            var type = typeof(Modding.Mod).Assembly.GetType(TypeName);
            var progress = type?.GetProperty("Progress", BindingFlags.Public | BindingFlags.Instance);
            return progress?.PropertyType == typeof(float) && typeof(Component).IsAssignableFrom(type) ? type : null;
        }

        public static PreloadBar TryFind(Type type) {
            var bar = UnityEngine.Object.FindObjectOfType(type) as Component;
            return bar != null ? new PreloadBar(bar, type.GetProperty("Progress")) : null;
        }
    }
}
