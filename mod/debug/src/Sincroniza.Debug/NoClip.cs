using UnityEngine;

namespace Sincroniza.Debug;

/// <summary>
/// Lets the knight pass through walls: while on, its body collides with nothing and gravity no longer pulls it,
/// so it moves where the directions point and stays where it is when none is held, never falling out of the map.
/// </summary>
public sealed class NoClip
{
    private const float Speed = 15f;
    // Holding dash covers a large room quickly.
    private const float FastSpeed = 35f;

    private bool _on;
    private Vector3 _position;

    public bool On => _on;

    public void Toggle()
    {
        HeroController hero = HeroController.instance;
        if (hero == null) return;
        _on = !_on;
        _position = hero.transform.position;
        Collider2D body = hero.GetComponent<Collider2D>();
        if (body != null) body.enabled = !_on;
        if (!_on) hero.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
        Modding.Logger.Log($"[Sincroniza Debug] Passing through walls turned {(_on ? "on" : "off")}.");
    }

    /// <summary>Moves the knight by the held directions; runs every frame.</summary>
    public void Update()
    {
        if (!_on) return;
        HeroController hero = HeroController.instance;
        InputHandler input = InputHandler.Instance;
        // A new room puts the knight at its door: the walk goes on from there.
        if (hero == null || input == null) { _on = false; return; }
        if ((hero.transform.position - _position).sqrMagnitude > 4f) _position = hero.transform.position;
        Collider2D body = hero.GetComponent<Collider2D>();
        if (body != null && body.enabled) body.enabled = false;
        HeroActions actions = input.inputActions;
        var direction = new Vector2(
            (actions.right.IsPressed ? 1f : 0f) - (actions.left.IsPressed ? 1f : 0f),
            (actions.up.IsPressed ? 1f : 0f) - (actions.down.IsPressed ? 1f : 0f));
        float speed = actions.dash.IsPressed ? FastSpeed : Speed;
        _position += (Vector3)(direction.normalized * speed * Time.unscaledDeltaTime);
        hero.transform.position = _position;
        hero.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
    }
}
