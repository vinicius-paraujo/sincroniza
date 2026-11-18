using UnityEngine;

namespace Sincroniza.Client.Benches
{
    public static class BenchGeometry
    {
        // Child renderers include the bench's glow and healing effects, which extend beyond its seats.
        public static float Width(GameObject bench)
        {
            var body = bench.GetComponent<SpriteRenderer>();
            if (body?.sprite == null) body = bench.transform.Find("Lit")?.GetComponent<SpriteRenderer>();
            return body?.sprite == null ? 0f : body.sprite.bounds.size.x * Mathf.Abs(body.transform.lossyScale.x);
        }
    }
}
