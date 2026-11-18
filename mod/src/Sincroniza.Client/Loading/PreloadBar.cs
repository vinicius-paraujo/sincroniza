using System;
using UnityEngine;

namespace Sincroniza.Client.Loading
{
    /// <summary>
    /// Finds the Modding API's preload bar, which is internal to the API and so reached by reflection.
    /// Any change in the API makes <see cref="TryFind"/> return null, and the API's own bar stays as it is.
    /// </summary>
    public sealed class PreloadBar
    {
        private const string TypeName = "Modding.ProgressBar";

        private readonly Component _bar;

        private PreloadBar(Component bar)
        {
            _bar = bar;
        }

        /// <summary>False once the API destroys the bar at the end of the preload.</summary>
        public bool Alive => _bar != null;

        /// <summary>The type of the API's bar, or null when this API version has no bar the screen can find.</summary>
        public static Type ReadableType()
        {
            var type = typeof(Modding.Mod).Assembly.GetType(TypeName);
            return type != null && typeof(Component).IsAssignableFrom(type) ? type : null;
        }

        public static PreloadBar TryFind(Type type)
        {
            var bar = UnityEngine.Object.FindObjectOfType(type) as Component;
            return bar != null ? new PreloadBar(bar) : null;
        }
    }
}
