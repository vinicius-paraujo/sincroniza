using UnityEngine;
using UnityEngine.UI;
using Sincroniza.Core.Visuals;

namespace Sincroniza.Client.Visuals
{
    public sealed class VisualPreview : MaskableGraphic
    {
        private tk2dSpriteDefinition _frame;
        private Texture _texture;
        private Vector2 _origin;
        private float _scale;
        public override Texture mainTexture => _texture != null ? _texture : base.mainTexture;

        public void Show(VisualSheets sheets, byte visual)
        {
            _texture = sheets.Preview(visual);
            _frame = null;
            if (_texture == null)
            {
                // Older art packages have no portrait; these frontal poses also keep Silly Knight's lollipop visible.
                var silly = visual == VisualCatalog.Bobao;
                var clip = HeroController.instance?.GetComponent<tk2dSpriteAnimator>()?.GetClipByName(silly ? "Exit Door To Idle" : "Turn");
                var frame = silly ? 1 : 0;
                if (clip != null && clip.frames.Length > frame)
                {
                    var first = clip.frames[frame];
                    _frame = first.spriteCollection.inst.spriteDefinitions[first.spriteId];
                    _texture = sheets.Texture(visual, false) ?? _frame.material.mainTexture;
                    var min = _frame.positions[0];
                    var max = min;
                    foreach (var position in _frame.positions) { min = Vector3.Min(min, position); max = Vector3.Max(max, position); }
                    _origin = new Vector2((min.x + max.x) / 2, (min.y + max.y) / 2);
                    _scale = Mathf.Min(rectTransform.rect.width / (max.x - min.x), rectTransform.rect.height / (max.y - min.y));
                }
            }
            SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (_texture == null) return;
            if (_frame != null)
            {
                for (var i = 0; i < _frame.positions.Length; i++)
                {
                    var position = _frame.positions[i];
                    mesh.AddVert(new Vector3((position.x - _origin.x) * _scale, (position.y - _origin.y) * _scale), color, _frame.uvs[i]);
                }
                for (var i = 0; i < _frame.indices.Length; i += 3) mesh.AddTriangle(_frame.indices[i], _frame.indices[i + 1], _frame.indices[i + 2]);
                return;
            }
            // The portrait keeps its source aspect ratio; the preview box never stretches the artwork.
            var scale = Mathf.Min(rectTransform.rect.width / _texture.width, rectTransform.rect.height / _texture.height);
            var x = _texture.width * scale / 2;
            var y = _texture.height * scale / 2;
            mesh.AddVert(new Vector3(-x, -y), color, new Vector2(0, 0));
            mesh.AddVert(new Vector3(-x, y), color, new Vector2(0, 1));
            mesh.AddVert(new Vector3(x, y), color, new Vector2(1, 1));
            mesh.AddVert(new Vector3(x, -y), color, new Vector2(1, 0));
            mesh.AddTriangle(0, 1, 2); mesh.AddTriangle(0, 2, 3);
        }
    }
}
