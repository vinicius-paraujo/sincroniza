using System.Linq;
using UnityEngine;

namespace Sincroniza.Client.Barrier
{
    /// <summary>
    /// The live trigger area that wakes a boss, wherever it runs: on the scene host the boss's own, elsewhere the one
    /// on HKMP's copy of the boss, since the original is switched off there.
    /// </summary>
    public sealed class StartArea
    {
        // How often an area not in the room yet is looked for again; searching every frame is costly.
        private const float LookAgain = 0.5f;

        private readonly string _name;
        private readonly string _owner;
        private Collider2D _area;
        private float _lookedAt = float.MinValue;

        public StartArea(string name, string owner)
        {
            _name = name;
            _owner = owner;
        }

        /// <summary>Whether the given knight stands in the area; false while no copy of the area is active.</summary>
        public bool Holds(Collider2D knight)
        {
            var area = Live();
            return area != null && knight != null && area.Distance(knight).isOverlapped;
        }

        private Collider2D Live()
        {
            if (_area != null && _area.enabled && _area.gameObject.activeInHierarchy) return _area;
            if (Time.unscaledTime - _lookedAt < LookAgain) return null;
            _lookedAt = Time.unscaledTime;
            var areas = Object.FindObjectsOfType<Collider2D>().Where(area => area.name == _name && area.enabled).ToArray();
            // An area named alike can belong to another enemy; the one under this boss, or its copy, is wanted.
            _area = areas.FirstOrDefault(area => Under(area.transform)) ?? (areas.Length == 1 ? areas[0] : null);
            return _area;
        }

        private bool Under(Transform item)
        {
            for (var parent = item.parent; parent != null; parent = parent.parent)
            {
                if (parent.name == _owner || parent.name == _owner + "(Clone)") return true;
            }
            return false;
        }
    }
}
