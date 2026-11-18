using System.Collections.Generic;
using UnityEngine;

namespace Sincroniza.Debug.Steps;

/// <summary>
/// Applies camera lock areas from the knight's position instead of from collisions. A spectator's knight
/// sits on a layer that triggers nothing, so the lock areas that need its collider are applied here.
/// </summary>
public sealed class CameraLockDriver : MonoBehaviour
{
    private readonly HashSet<CameraLockArea> _applied = new HashSet<CameraLockArea>();

    public static void Enable()
    {
        GameObject hero = HeroController.instance.gameObject;
        if (hero.GetComponent<CameraLockDriver>() == null)
        {
            hero.AddComponent<CameraLockDriver>();
        }
    }

    private void Update()
    {
        CameraController camera = GameManager.instance.cameraCtrl;
        var position = (Vector2)transform.position;

        foreach (CameraLockArea area in FindObjectsOfType<CameraLockArea>())
        {
            Collider2D box = area.GetComponent<Collider2D>();
            bool inside = box != null && box.enabled && box.OverlapPoint(position);
            if (inside && _applied.Add(area))
            {
                camera.LockToArea(area);
            }
            else if (!inside && _applied.Remove(area))
            {
                camera.ReleaseLock(area);
            }
        }
    }
}
