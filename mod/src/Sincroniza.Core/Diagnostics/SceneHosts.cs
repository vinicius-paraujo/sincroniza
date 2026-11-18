using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Diagnostics
{
    /// <summary>Tracks fresh host claims, without mistaking a brief handover overlap for a persistent conflict.</summary>
    public sealed class SceneHosts
    {
        private readonly Dictionary<ushort, (string Scene, double Time)> _hosting = new Dictionary<ushort, (string, double)>();
        private readonly Dictionary<string, double> _conflicts = new Dictionary<string, double>();
        public IReadOnlyList<ushort> Report(ushort player, string scene, bool isHost) => Report(player, scene, isHost, 0);
        public IReadOnlyList<ushort> Report(ushort player, string scene, bool isHost, double now)
        {
            var same = _hosting.TryGetValue(player, out var previous) && previous.Scene == scene;
            if (!isHost || string.IsNullOrEmpty(scene)) { Remove(player); return new ushort[0]; }
            if (!same) Remove(player);
            _hosting[player] = (scene, now);
            var hosts = HostsOf(scene);
            return !same && hosts.Count > 1 ? hosts : (IReadOnlyList<ushort>)new ushort[0];
        }
        public void Remove(ushort player)
        {
            if (!_hosting.TryGetValue(player, out var previous)) return;
            _hosting.Remove(player);
            if (HostsOf(previous.Scene).Count < 2) _conflicts.Remove(previous.Scene);
        }
        public IReadOnlyList<ushort> HostsOf(string scene) => _hosting.Where(p => p.Value.Scene == scene).Select(p => p.Key).OrderBy(id => id).ToArray();
        public bool PersistentConflict(string scene, double now)
        {
            foreach (var id in _hosting.Where(p => now - p.Value.Time > 3).Select(p => p.Key).ToArray()) _hosting.Remove(id);
            foreach (var room in _conflicts.Keys.Where(r => HostsOf(r).Count < 2).ToArray()) _conflicts.Remove(room);
            if (HostsOf(scene).Count < 2) return false;
            if (!_conflicts.TryGetValue(scene, out var since)) { _conflicts[scene] = now; return false; }
            return now - since >= 2;
        }
        public void Clear() { _hosting.Clear(); _conflicts.Clear(); }
    }
}
