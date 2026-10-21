using System;
using System.Collections.Generic;
using System.Linq;

namespace Sincroniza.Core.Barrier {
    /// <summary>
    /// The players waiting at the start of each boss fight. A fight starts as soon as the number waiting
    /// reaches N, whether because the last player arrived or because N dropped when someone disconnected.
    /// </summary>
    public sealed class WaitingRoom {
        private readonly Dictionary<string, HashSet<ushort>> _waiting = new Dictionary<string, HashSet<ushort>>();
        private int _playerCount;

        public WaitingRoom(int playerCount) {
            _playerCount = playerCount;
        }

        /// <summary>Raised with the fight id when everyone is waiting; the fight's waiting list is then cleared.</summary>
        public event Action<string> FightReady;

        /// <summary>Raised with the fight id whenever its waiting list changes.</summary>
        public event Action<string> Changed;

        public int Waiting(string fightId) => _waiting.TryGetValue(fightId, out var players) ? players.Count : 0;

        public bool IsWaiting(string fightId, ushort playerId) =>
            _waiting.TryGetValue(fightId, out var players) && players.Contains(playerId);

        public void Arrive(string fightId, ushort playerId) {
            // A player waits at one fight at a time; arriving elsewhere means it left the previous one.
            LeaveAll(playerId, except: fightId);

            if (!_waiting.TryGetValue(fightId, out var players)) {
                players = new HashSet<ushort>();
                _waiting[fightId] = players;
            }

            if (players.Add(playerId)) {
                Changed?.Invoke(fightId);
                StartIfComplete(fightId);
            }
        }

        public void Leave(string fightId, ushort playerId) {
            if (_waiting.TryGetValue(fightId, out var players) && players.Remove(playerId)) {
                Changed?.Invoke(fightId);
            }
        }

        /// <summary>A disconnected player stops waiting everywhere.</summary>
        public void Remove(ushort playerId) => LeaveAll(playerId, except: null);

        /// <summary>Updates N. A lower N can complete a fight that was waiting for the player who left.</summary>
        public void SetPlayerCount(int playerCount) {
            _playerCount = playerCount;
            foreach (var fightId in _waiting.Keys.ToList()) {
                StartIfComplete(fightId);
            }
        }

        private void LeaveAll(ushort playerId, string except) {
            foreach (var fightId in _waiting.Keys.ToList()) {
                if (fightId != except) {
                    Leave(fightId, playerId);
                }
            }
        }

        private void StartIfComplete(string fightId) {
            if (_playerCount <= 0 || Waiting(fightId) < _playerCount) {
                return;
            }

            _waiting.Remove(fightId);
            FightReady?.Invoke(fightId);
        }
    }
}
