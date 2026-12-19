using System.Collections.Generic;
using Hkmp.Api.Client;
using Sincroniza.Client.Session;
using Sincroniza.Core.Bosses.Targeting;
using Sincroniza.Core.Session;
using UnityEngine;

namespace Sincroniza.Client.Bosses.Targeting;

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
        int? id = NearestTarget.Choose(origin.x, origin.y, Candidates());
        return ObjectOf(id);
    }

    /// <summary>The nearest player, unless the current target is still eligible and nobody is clearly nearer.</summary>
    public GameObject KeepingCurrent(Vector2 origin, GameObject current)
    {
        int? id = StickyTarget.Choose(origin.x, origin.y, Candidates(), IdOf(current));
        return ObjectOf(id);
    }

    /// <summary>Whether an enemy at this origin that aims at this knight would keep it under the target policy.</summary>
    public bool Keeps(Vector2 origin, GameObject current) => current != null && KeepingCurrent(origin, current) == current;

    /// <summary>The knights of the other players that an enemy may notice: alive, in this room and not spectating.</summary>
    public IEnumerable<GameObject> OtherKnights()
    {
        foreach (IClientPlayer player in _manager.Players)
        {
            if (player.PlayerObject == null || !player.IsInLocalScene || !player.PlayerObject.activeInHierarchy) continue;
            if (_combat.StatusOf(player.Id) != CombatStatus.Alive) continue;
            yield return player.PlayerObject;
        }
    }

    private GameObject ObjectOf(int? id)
    {
        if (!id.HasValue) return null;
        return id == LocalId ? HeroController.instance.gameObject : _manager.GetPlayer((ushort)id.Value)?.PlayerObject;
    }

    private int? IdOf(GameObject knight)
    {
        if (knight == null) return null;
        if (HeroController.instance != null && knight == HeroController.instance.gameObject) return LocalId;
        foreach (IClientPlayer player in _manager.Players)
        {
            if (player.PlayerObject == knight) return player.Id;
        }
        return null;
    }

    private IEnumerable<TargetCandidate> Candidates()
    {
        HeroController hero = HeroController.instance;
        if (hero != null)
        {
            yield return Candidate(LocalId, hero.gameObject, _combat.LocalStatus, hero.gameObject.activeInHierarchy);
        }

        foreach (IClientPlayer player in _manager.Players)
        {
            if (player.PlayerObject == null) continue;
            yield return Candidate(player.Id, player.PlayerObject, _combat.StatusOf(player.Id),
                player.IsInLocalScene && player.PlayerObject.activeInHierarchy);
        }
    }

    private static TargetCandidate Candidate(int id, GameObject obj, CombatStatus status, bool present)
    {
        Vector3 position = obj.transform.position;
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
