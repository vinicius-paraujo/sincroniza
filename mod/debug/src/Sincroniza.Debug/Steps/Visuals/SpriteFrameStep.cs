using System.Globalization;
using System.Linq;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps;

// Reports where one frame of a knight animation sits in its atlas, so tools outside the game can crop it.
public sealed class SpriteFrameStep : IStep
{
    private readonly string _clip;
    private readonly int _frame;

    public SpriteFrameStep(string clip, int frame)
    {
        _clip = clip; _frame = frame;
    }

    public string Description => $"sprite frame {_clip} #{_frame}";

    public void Start() { }

    public StepResult Poll()
    {
        tk2dSpriteAnimationClip clip = HeroController.instance?.GetComponent<tk2dSpriteAnimator>()?.GetClipByName(_clip);
        if (clip == null || clip.frames.Length <= _frame) return StepResult.Failed($"no frame {_frame} in {_clip}");
        tk2dSpriteAnimationFrame frame = clip.frames[_frame];
        tk2dSpriteDefinition sprite = frame.spriteCollection.inst.spriteDefinitions[frame.spriteId];
        string Pairs(System.Collections.Generic.IEnumerable<string> items) => string.Join(" ", items.ToArray());
        string positions = Pairs(sprite.positions.Select(p => p.x.ToString("R", CultureInfo.InvariantCulture) + "," + p.y.ToString("R", CultureInfo.InvariantCulture)));
        string uvs = Pairs(sprite.uvs.Select(uv => uv.x.ToString("R", CultureInfo.InvariantCulture) + "," + uv.y.ToString("R", CultureInfo.InvariantCulture)));
        string indices = string.Join(",", sprite.indices.Select(i => i.ToString(CultureInfo.InvariantCulture)).ToArray());
        return StepResult.Succeeded($"name={sprite.name} texture={sprite.material.mainTexture.name} {sprite.material.mainTexture.width}x{sprite.material.mainTexture.height} positions={positions} uvs={uvs} indices={indices}");
    }
}
