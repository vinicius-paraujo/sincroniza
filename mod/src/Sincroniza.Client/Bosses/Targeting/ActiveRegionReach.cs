using System;
using Sincroniza.Core.Logging;
using UnityEngine;

namespace Sincroniza.Client.Bosses.Targeting;

/// <summary>
/// Switches on the machines of enemies that come into view of any player, and not only into the local view.
/// </summary>
/// <remarks>
/// Many enemies start with their machines off and an <see cref="FSMActivator"/> that turns them on when the box that
/// follows the camera, the game's <see cref="ActiveRegion"/>, touches them. On the scene host that box follows the
/// host's view, so an enemy beside another player stayed off. A box of the same size, centred on each other player's
/// knight, which that player's camera follows, switches them on as well.
/// </remarks>
public sealed class ActiveRegionReach
{
    private const float Interval = 0.25f;
    private readonly TargetPlayers _players;
    private readonly ILog _log;
    private readonly Collider2D[] _found = new Collider2D[64];
    private float _next;

    public ActiveRegionReach(TargetPlayers players, ILog log)
    {
        _players = players;
        _log = log;
    }

    public void Register() => Modding.ModHooks.HeroUpdateHook += OnHeroUpdate;

    private void OnHeroUpdate()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + Interval;
        try
        {
            ActiveRegion region = UnityEngine.Object.FindObjectOfType<ActiveRegion>();
            BoxCollider2D box = region == null ? null : region.GetComponent<BoxCollider2D>();
            if (box == null) return;
            Vector2 size = box.bounds.size;
            foreach (GameObject knight in _players.OtherKnights())
            {
                int count = Physics2D.OverlapBoxNonAlloc(knight.transform.position, size, 0f, _found);
                for (int i = 0; i < count; i++)
                {
                    FSMActivator activator = _found[i].GetComponent<FSMActivator>();
                    // The activator remembers that it ran, so calling it again for an enemy already on does nothing.
                    if (activator != null && activator.isActiveAndEnabled) activator.Activate();
                }
            }
        }
        catch (Exception e)
        {
            _log.Error($"Could not switch on the enemies in view of the other players: {e}");
        }
    }
}
