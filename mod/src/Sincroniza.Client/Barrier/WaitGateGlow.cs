using UnityEngine;

namespace Sincroniza.Client.Barrier
{
    /// <summary>A slow breathing of the gate's light, so it reads as a barrier of energy and not as a wall.</summary>
    public sealed class WaitGateGlow : MonoBehaviour
    {
        public SpriteRenderer Renderer { get; set; }
        public float Strength { get; set; } = 1f;

        private void Update()
        {
            if (Renderer == null) return;
            var breath = 0.8f + 0.2f * Mathf.Sin(Time.time * 2.4f);
            Renderer.color = new Color(1f, 1f, 1f, Strength * breath);
        }
    }
}
