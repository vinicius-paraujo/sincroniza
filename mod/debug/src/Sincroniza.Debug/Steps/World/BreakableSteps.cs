using System.Reflection;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

// Breaks a breakable wall in the current room the way a nail hit does, with its debris.
public sealed class BreakWallStep : IStep
{
    private readonly string _object;

    public BreakWallStep(string obj) => _object = obj;

    public string Description => $"break {_object}";

    public void Start() { }

    public StepResult Poll()
    {
        Breakable wall = BreakableWall.Find(_object);
        if (wall == null) return StepResult.Waiting($"{_object} not in the room");
        wall.BreakSelf();
        return StepResult.Succeeded();
    }
}

// Waits until a breakable wall in the current room looks and behaves broken: marked broken, its whole sprite
// hidden and its collider off, so the player can walk through it.
public sealed class ExpectWallBrokenStep : IStep
{
    private readonly string _object;

    public ExpectWallBrokenStep(string obj) => _object = obj;

    public string Description => $"expect {_object} to be broken";

    public void Start() { }

    public StepResult Poll()
    {
        Breakable wall = BreakableWall.Find(_object);
        if (wall == null) return StepResult.Waiting($"{_object} not in the room");

        bool marked = BreakableWall.IsBroken(wall);
        Collider2D body = wall.GetComponent<Collider2D>();
        bool solid = body != null && body.enabled;
        Renderer whole = BreakableWall.WholeRenderer(wall);
        bool shown = whole != null && whole.enabled;

        string state = $"marked broken {marked}, collider on {solid}, sprite shown {shown}";
        return marked && !solid && !shown ? StepResult.Succeeded(state) : StepResult.Waiting(state);
    }
}

internal static class BreakableWall
{
    private static readonly FieldInfo Broken = typeof(Breakable).GetField("isBroken", BindingFlags.Instance | BindingFlags.NonPublic);

    public static Breakable Find(string name)
    {
        foreach (Breakable wall in Object.FindObjectsOfType<Breakable>())
        {
            if (wall.gameObject.name == name) return wall;
        }

        return null;
    }

    private static readonly FieldInfo Whole = typeof(Breakable).GetField("wholeRenderer", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    public static bool IsBroken(Breakable wall) => (bool)Broken.GetValue(wall);

    public static Renderer WholeRenderer(Breakable wall) => Whole?.GetValue(wall) as Renderer;
}
