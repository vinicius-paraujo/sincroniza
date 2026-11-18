using HutongGames.PlayMaker;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    // Breaks a Geo rock with the knight's own nail, so the rock's FSM, its coins and HKMP's watch of its
    // "Hits" variable all run as in play.
    public sealed class StrikeGeoRockStep : IStep, IForcedStep
    {
        private const float Interval = 0.45f;
        private readonly string _name;
        private float _placed;
        private float _lastAttack;
        private int _attacks;

        public StrikeGeoRockStep(string name) { _name = name; }

        public string Description => $"break {_name} with the native nail attack";

        public void Start() { }

        public StepResult Poll()
        {
            var hits = GeoRocks.Hits(_name);
            if (!Game.InGame || hits == null) return StepResult.Waiting($"{_name} not in the room");
            var hero = HeroController.instance;
            if (hits.Value <= 0)
            {
                hero.AffectedByGravity(true);
                hero.GetComponent<Rigidbody2D>().isKinematic = false;
                return StepResult.Succeeded($"broken after {_attacks} attacks");
            }

            if (_placed == 0)
            {
                hero.AffectedByGravity(false);
                hero.GetComponent<Rigidbody2D>().isKinematic = true;
                hero.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
                hero.FaceRight();
                _placed = Time.unscaledTime;
            }

            // A trigger only fires on entering, and a knight held still can stop re-entering the rock.
            var offset = _attacks % 2 == 0 ? -1.5f : -1.2f;
            hero.transform.position = GeoRocks.Find(_name).transform.position + new Vector3(offset, 0, 0);
            if (Time.unscaledTime - _placed > 1f && Time.unscaledTime - _lastAttack > Interval)
            {
                _lastAttack = Time.unscaledTime;
                _attacks++;
                hero.Attack(GlobalEnums.AttackDirection.normal);
            }

            return StepResult.Waiting($"{hits.Value} hits left after {_attacks} attacks; {Probe(hero)}");
        }

        // A stall can be the rock's FSM, its collider or an attack that never starts; the timeout message tells which.
        private string Probe(HeroController hero)
        {
            var rock = GeoRocks.Find(_name);
            var fsm = rock.GetComponent<PlayMakerFSM>();
            var collider = rock.GetComponent<Collider2D>();
            return $"state {fsm.ActiveStateName}, collider {collider?.enabled}, rock at {rock.transform.position}, " +
                $"hero at {hero.transform.position}, attacking {hero.cState.attacking}, " +
                $"events {string.Join(",", System.Linq.Enumerable.Select(fsm.FsmEvents, e => e.Name))}";
        }
    }

    // The same break as a player does it: the knight walks to the rock on the ground and swings from reach.
    public sealed class WalkStrikeGeoRockStep : IStep, System.IDisposable
    {
        private const float Reach = 1.0f;
        private const float Interval = 0.45f;
        private const float GiveUpSeconds = 15f;
        private readonly string _name;
        private VirtualPad _pad;
        private float _started, _lastAttack;
        private int _attacks;

        public WalkStrikeGeoRockStep(string name) { _name = name; }

        public string Description => $"walk to {_name} and break it with the nail";

        public void Start() { _started = Time.unscaledTime; }

        private float Offset(HeroController hero)
        {
            var rock = GeoRocks.Find(_name);
            if (rock == null) return 0f;
            // Measured to the rock's edge, because the nail's reach starts at the knight, not at the rock's centre.
            var box = rock.GetComponent<Collider2D>().bounds;
            var x = hero.transform.position.x;
            return x < box.min.x ? box.min.x - x : x > box.max.x ? box.max.x - x : 0f;
        }

        public StepResult Poll()
        {
            var hits = GeoRocks.Hits(_name);
            if (!Game.InControl || hits == null) return StepResult.Waiting(Game.Describe());
            var hero = HeroController.instance;
            if (_pad == null) _pad = new VirtualPad(k => Mathf.Abs(Offset(k)) <= Reach ? 0f : Mathf.Sign(Offset(k)));
            if (hits.Value <= 0) return StepResult.Succeeded($"broken after {_attacks} attacks, knight at {(Vector2)hero.transform.position}");
            _pad.Update(hero);
            var offset = Offset(hero);
            if (Mathf.Abs(offset) <= Reach && Time.unscaledTime - _lastAttack > Interval)
            {
                _lastAttack = Time.unscaledTime;
                _attacks++;
                _pad.Attack(hero, offset);
            }
            if (Time.unscaledTime - _started > GiveUpSeconds)
                return StepResult.Inconclusive($"{hits.Value} hits left after {_attacks} attacks; knight at {(Vector2)hero.transform.position}, offset {offset:F2}, rock {GeoRocks.Find(_name).GetComponent<Collider2D>().bounds}");
            return StepResult.Waiting($"{hits.Value} hits left, offset {offset:F2}");
        }

        public void Dispose() { _pad?.Dispose(); _pad = null; }
    }

    // "intact" means at least one hit is left; the expected state is read from the rock in the room, which
    // is what a player sees and what HKMP changes when another player's update arrives.
    public sealed class ExpectGeoRockStep : IStep
    {
        private readonly string _name;
        private readonly bool _broken;

        public ExpectGeoRockStep(string name, string state)
        {
            if (state != "broken" && state != "intact") throw new ScenarioException("Expected a Geo rock broken or intact.");
            _name = name;
            _broken = state == "broken";
        }

        public string Description => $"expect {_name} to be {(_broken ? "broken" : "intact")}";

        public void Start() { }

        public StepResult Poll()
        {
            var hits = GeoRocks.Hits(_name);
            if (hits == null) return StepResult.Waiting($"{_name} not in the room");
            return (hits.Value <= 0) == _broken
                ? StepResult.Succeeded($"{hits.Value} hits left")
                : StepResult.Waiting($"{hits.Value} hits left");
        }
    }

    // Replicated nail swings can strike the host's own copy of a rock and report it from there. Turning the
    // copy's colliders off leaves the server as the only way this player can learn the rock broke.
    public sealed class ShieldGeoRockStep : IStep
    {
        private readonly string _name;

        public ShieldGeoRockStep(string name) { _name = name; }

        public string Description => $"make the local copy of {_name} impossible to hit";

        public void Start() { }

        public StepResult Poll()
        {
            var rock = GeoRocks.Find(_name);
            if (rock == null) return StepResult.Waiting($"{_name} not in the room");
            var colliders = rock.GetComponentsInChildren<Collider2D>();
            foreach (var collider in colliders) collider.enabled = false;
            return StepResult.Succeeded($"{colliders.Length} colliders off");
        }
    }

    internal static class GeoRocks
    {
        public static GeoRock Find(string name)
        {
            foreach (var rock in Object.FindObjectsOfType<GeoRock>())
            {
                if (rock.gameObject.name == name) return rock;
            }

            return null;
        }

        public static FsmInt Hits(string name) => Find(name)?.GetComponent<PlayMakerFSM>()?.FsmVariables.GetFsmInt("Hits");
    }
}
