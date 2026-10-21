using UnityEngine;

namespace Sincroniza.Client.Benches {
    public static class BenchGeometry {
        // The drawn width of the bench, from its own renderers; particles and glows would widen it.
        public static float Width(GameObject bench) {
            Bounds? bounds = null;
            foreach (var renderer in bench.GetComponentsInChildren<Renderer>()) {
                if (!renderer.enabled || !(renderer is MeshRenderer || renderer is SpriteRenderer)) continue;
                if (bounds.HasValue) {
                    var merged = bounds.Value;
                    merged.Encapsulate(renderer.bounds);
                    bounds = merged;
                } else {
                    bounds = renderer.bounds;
                }
            }

            return bounds?.size.x ?? 0f;
        }
    }
}
