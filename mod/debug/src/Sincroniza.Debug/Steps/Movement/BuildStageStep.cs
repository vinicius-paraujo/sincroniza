using System.Collections.Generic;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Builds a small stage of terrain high above the room, where the abilities can be played the same way every
    /// time, away from anything the room holds: a floor, a low wall on the left with a ledge on top of it, to climb
    /// onto, and a tall wall on the right, to cling to and jump from. Its own terrain is what the game's walls and
    /// floors are made of, so the knight stands, clings and slides on it as on any other.
    /// </summary>
    public sealed class BuildStageStep : IStep
    {
        public const float Floor = 200f;
        public const float Left = 0f;
        public const float Right = 40f;
        public const float LedgeHeight = 12f;

        private const int TerrainLayer = 8;
        private static readonly List<GameObject> Built = new List<GameObject>();

        public string Description => "build the ability stage";
        public void Start() { }

        public StepResult Poll()
        {
            if (HeroController.instance == null || !Game.InControl) return StepResult.Waiting(Game.Describe());
            foreach (var block in Built) if (block != null) Object.Destroy(block);
            Built.Clear();
            // Floor, wider than the walls, so nothing at their foot is a gap.
            Block("Floor", new Vector2((Left + Right) / 2f, Floor - 1f), new Vector2(Right - Left + 20f, 2f));
            // The low wall and the ledge on top of it, reaching back to the left.
            Block("Low Wall", new Vector2(Left - 1f, Floor + LedgeHeight / 2f), new Vector2(2f, LedgeHeight));
            Block("Ledge", new Vector2(Left - 8f, Floor + LedgeHeight - 0.5f), new Vector2(16f, 1f));
            // The tall wall, too high to climb over.
            Block("Tall Wall", new Vector2(Right + 1f, Floor + 20f), new Vector2(2f, 40f));
            return StepResult.Succeeded($"floor at {Floor} from {Left} to {Right}, ledge {LedgeHeight} above it on the left");
        }

        private static void Block(string name, Vector2 centre, Vector2 size)
        {
            var block = new GameObject("Sincroniza Debug Stage " + name) { layer = TerrainLayer };
            block.transform.position = new Vector3(centre.x, centre.y, 0f);
            block.AddComponent<BoxCollider2D>().size = size;
            var look = new GameObject("Look");
            look.transform.SetParent(block.transform, false);
            look.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sprite = look.AddComponent<SpriteRenderer>();
            sprite.sprite = Square();
            sprite.color = new Color(0.35f, 0.35f, 0.4f, 1f);
            Built.Add(block);
        }

        private static Sprite _square;

        private static Sprite Square()
        {
            if (_square != null) return _square;
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            return _square = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }
    }
}
