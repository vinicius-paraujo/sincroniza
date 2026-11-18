using System.Collections.Generic;
using Hkmp.Api.Client;
using Sincroniza.Client.Session;
using Sincroniza.Core.Bosses.Targeting;
using Sincroniza.Core.Session;
using UnityEngine;

namespace Sincroniza.Client.Bosses.Targeting
{
    public sealed class TargetPlayers
    {
        private const int LocalId = -1;
        private readonly IClientManager _manager;
        private readonly CombatPlayers _combat;

        public TargetPlayers(IClientManager manager, CombatPlayers combat)
        {
            _manager = manager;
            _combat = combat;
        }

        public GameObject Nearest(Vector2 origin)
        {
            var id = NearestTarget.Choose(origin.x, origin.y, Candidates());
            if (!id.HasValue) return null;
            return id == LocalId ? HeroController.instance.gameObject : _manager.GetPlayer((ushort)id.Value)?.PlayerObject;
        }

        private IEnumerable<TargetCandidate> Candidates()
        {
            var hero = HeroController.instance;
            if (hero != null)
            {
                yield return Candidate(LocalId, hero.gameObject, _combat.LocalStatus, hero.gameObject.activeInHierarchy);
            }

            foreach (var player in _manager.Players)
            {
                if (player.PlayerObject == null) continue;
                yield return Candidate(player.Id, player.PlayerObject, _combat.StatusOf(player.Id),
                    player.IsInLocalScene && player.PlayerObject.activeInHierarchy);
            }
        }

        private static TargetCandidate Candidate(int id, GameObject obj, CombatStatus status, bool present)
        {
            var position = obj.transform.position;
            return new TargetCandidate
            {
                Id = id,
                X = position.x,
                Y = position.y,
                Present = present,
                Alive = status == CombatStatus.Alive,
                Spectating = status == CombatStatus.Spectating,
            };
        }
    }
}
