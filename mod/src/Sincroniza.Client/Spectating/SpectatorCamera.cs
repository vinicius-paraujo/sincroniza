using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sincroniza.Client.Spectating;

public sealed class SpectatorCamera
{
    private readonly HashSet<CameraLockArea> _areas = new HashSet<CameraLockArea>();
    private readonly HashSet<CameraLockArea> _applied = new HashSet<CameraLockArea>();

    public void Loaded(Scene scene)
    {
        foreach (CameraLockArea area in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CameraLockArea>(true))) Track(area);
    }

    public void Track(CameraLockArea area) => _areas.Add(area);

    public void Unloaded(Scene scene)
    {
        _areas.RemoveWhere(area => area == null || area.gameObject.scene == scene);
        _applied.RemoveWhere(area => area == null || area.gameObject.scene == scene);
    }

    public void Follow(Vector3 position)
    {
        HeroController hero = HeroController.instance;
        if (hero == null) return;
        hero.transform.position = position;
        CameraController camera = GameManager.instance.cameraCtrl;
        foreach (CameraLockArea area in _areas)
        {
            if (area == null) continue;
            Collider2D collider = area.GetComponent<Collider2D>();
            bool inside = area.gameObject.activeInHierarchy && collider != null && collider.enabled && collider.OverlapPoint(position);
            if (inside)
            {
                _applied.Add(area);
                // Native exit callbacks can release a lock after a layer change; mirror OnTriggerStay's retry.
                camera.LockToArea(area);
            }
            else if (_applied.Remove(area)) camera.ReleaseLock(area);
        }
    }

    public void Reset()
    {
        CameraController camera = GameManager.instance?.cameraCtrl;
        if (camera != null) foreach (CameraLockArea area in _applied) if (area != null) camera.ReleaseLock(area);
        _applied.Clear();
    }
}
