// Deterministic state/scene doubles execute the production retention algorithm without a Unity process.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
namespace UnityEngine
{
    public class MonoBehaviour { protected static void DontDestroyOnLoad(GameObject obj) { } }
    public class GameObject
    {
        public GameObject(string name) : this(name, new SceneManagement.Scene("Test")) { }
        public T AddComponent<T>() where T : new() => new T();
        public bool activeInHierarchy = true;
        public string name; public SceneManagement.Scene scene; public Transform transform = new Transform();
        public readonly List<Renderer> Renderers = new List<Renderer>();
        public readonly List<PlayMakerFSM> Machines = new List<PlayMakerFSM>();
        public HealthManager Health;
        public HeroController Hero;
        public T GetComponentInParent<T>() where T : class => (Health as T) ?? (Hero as T);
        public Rigidbody2D Body = new Rigidbody2D();
        public GameObject(string name, SceneManagement.Scene scene) { this.name = name; this.scene = scene; scene.Roots.Add(this); }
        public T[] GetComponentsInChildren<T>(bool includeInactive) => typeof(T) == typeof(Renderer) ? Renderers.Cast<T>().ToArray() : Machines.Cast<T>().ToArray();
        public T GetComponent<T>() where T : class => Body as T;
    }
    public class Renderer { public bool forceRenderingOff; public bool enabled = true; }
    public class Transform { public Vector3 position; }
    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y);
        public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0f);
    }
    public static class Time { public static float unscaledDeltaTime = 0.02f; }
    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
        public Vector2 center => new Vector2(x + width / 2f, y + height / 2f);
    }
    public struct Vector2
    {
        public static Vector2 zero => default;
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static float Distance(Vector2 a, Vector2 b) => (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y));
    }
    public class Collider2D { public GameObject gameObject; public bool OverlapPoint(Vector2 point) => false; }
    public enum RigidbodyConstraints2D { None = 0, FreezeRotation = 4, FreezeAll = 7 }
    public class Rigidbody2D { public Vector2 velocity, position; public RigidbodyConstraints2D constraints; }
}
namespace Sincroniza.Client.Hero
{
    // Terrain is not simulated; tests choose whether the floor is there.
    public static class GroundProbe { public static bool Floor = true; public static bool Beneath(UnityEngine.Vector2 point) => Floor; }
}
namespace UnityEngine.SceneManagement
{
    public sealed class Scene
    {
        public string name; public readonly List<UnityEngine.GameObject> Roots = new List<UnityEngine.GameObject>();
        public Scene(string name) { this.name = name; }
        public UnityEngine.GameObject[] GetRootGameObjects() => Roots.ToArray();
    }
}
public class PlayMakerFSM
{
    public bool enabled = true;
    public UnityEngine.GameObject gameObject; public HutongGames.PlayMaker.Fsm Fsm; public string FsmName;
    public string name => gameObject.name; public string ActiveStateName => Fsm.ActiveState?.Name;
    public PlayMakerFSM(UnityEngine.GameObject gameObject, string name)
    {
        this.gameObject = gameObject; FsmName = name; Fsm = new HutongGames.PlayMaker.Fsm { Owner = this };
        gameObject.Machines.Add(this);
    }
    public FsmTemplate FsmTemplate;
    // As in PlayMaker, a component made from a template replaces its machine with a fresh copy that has no state.
    public void Preprocess()
    {
        if (FsmTemplate != null) Fsm = new HutongGames.PlayMaker.Fsm { Owner = this, States = Fsm.States };
        Fsm.Preprocessed = true;
    }
    public void SetState(string state) => Fsm.SetState(state);
    public void SendEvent(string name) => Fsm.Event(HutongGames.PlayMaker.FsmEvent.GetFsmEvent(name));
}
public class FsmTemplate { }
public class HealthManager { public UnityEngine.GameObject gameObject; public UnityEngine.GameObject battleScene; }
public class HeroController
{
    public UnityEngine.Transform transform => gameObject.transform;
    public State cState = new State();
    public class State { public bool transitioning, dead, dashing, attacking, recoiling; public bool onGround = true; }
    public static HeroController instance;
    public UnityEngine.GameObject gameObject;
    public bool acceptingInput = true;
    public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
    public void RelinquishControl() => acceptingInput = false;
    public void RegainControl() => acceptingInput = true;
    public void IgnoreInput() => acceptingInput = false;
    public void AcceptInput() => acceptingInput = true;
}
public class PlayerData
{
    public static PlayerData instance = new PlayerData();
    public int health = 9;
    private bool _invincible;
    public bool GetBool(string key) => _invincible;
    public void SetBool(string key, bool value) => _invincible = value;
}
namespace HutongGames.PlayMaker
{
    public class Fsm
    {
        public PlayMakerFSM Owner; public UnityEngine.GameObject GameObject => Owner.gameObject;
        public string ActiveStateName => ActiveState?.Name;
        public bool Preprocessed; public FsmState ActiveState; public FsmState[] States = new FsmState[0];
        public void Preprocess(PlayMakerFSM owner) => Preprocessed = true;
        public FsmTransition[] GlobalTransitions = new FsmTransition[0];
        public FsmState GetState(string name) => States.FirstOrDefault(s => s.Name == name);
        public void Event(FsmEvent evt)
        {
            if (MonoMod.RuntimeDetour.Hook.Event is Action<Action<Fsm, FsmEvent, FsmEventData>, Fsm, FsmEvent, FsmEventData> hook)
                hook((fsm, e, data) => fsm.ProcessEvent(e, data), this, evt, null);
            else ProcessEvent(evt, null);
        }
        public void ProcessEvent(FsmEvent evt, FsmEventData data)
        {
            FsmTransition transition = GlobalTransitions.Concat(ActiveState.Transitions).FirstOrDefault(t => t.EventName == evt.Name);
            if (transition != null) SetState(transition.ToState);
        }
        public void SetState(string name)
        {
            FsmState state = ActiveState = GetState(name);
            if (MonoMod.RuntimeDetour.Hook.Enter is Action<Action<FsmState>, FsmState> hook) hook(s => s.OnEnter(), state);
            else state.OnEnter();
        }
    }
    public class FsmState
    {
        public Fsm Fsm; public string Name; public FsmStateAction[] Actions = new FsmStateAction[0];
        public FsmTransition[] Transitions = new FsmTransition[0];
        public FsmState(Fsm fsm) { Fsm = fsm; }
        public void OnEnter() { foreach (FsmStateAction action in Actions) action.OnEnter(); }
    }
    public abstract class FsmStateAction { public virtual void OnEnter() { } }
    public class FsmEventData { }
    public class FsmEvent
    {
        public string Name;
        private static readonly Dictionary<string, FsmEvent> Events = new Dictionary<string, FsmEvent>();
        public static FsmEvent GetFsmEvent(string name)
        {
            if (!Events.TryGetValue(name, out FsmEvent evt)) Events[name] = evt = new FsmEvent { Name = name };
            return evt;
        }
    }
    public class FsmTransition { public FsmEvent FsmEvent; public string EventName => FsmEvent.Name; public string ToState; public FsmState ToFsmState; }
}
namespace MonoMod.RuntimeDetour
{
    public sealed class Hook
    {
        public static object Enter;
        public static object Event;
        public static object Damage;
        public static object Slash;
        public Hook(MethodInfo method, Delegate hook) { if (method.Name == "OnEnter") Enter = hook; else if (method.Name == "OnTriggerEnter2D") Slash = hook; else if (method.Name == "DoDamage") Damage = hook; else Event = hook; }
    }
}

public class HitInstance { }
public class DamageEnemies
{
    private void DoDamage(UnityEngine.GameObject target) { }
}
namespace UnityEngine.SceneManagement
{
    public static class SceneManager
    {
        public static Scene Current;
        public static Scene GetActiveScene() => Current;
        public static event Action<Scene, Scene> activeSceneChanged;
        public static event Action<Scene> sceneUnloaded;
        public static event Action<Scene, int> sceneLoaded;
        public static void Change(Scene next) { Scene old = Current; Current = next; activeSceneChanged?.Invoke(old, next); }
        public static void Load(Scene scene) => sceneLoaded?.Invoke(scene, 0);
        public static void Unload(Scene scene) => sceneUnloaded?.Invoke(scene);
    }
}
namespace On
{
    public static class HeroController
    {
        public delegate void orig_TakeDamage(global::HeroController hero, UnityEngine.GameObject source, int side, int damage, int hazard);
        public static event Action<orig_TakeDamage, global::HeroController, UnityEngine.GameObject, int, int, int> TakeDamage;
        public static void Hit(UnityEngine.GameObject source, Action original) =>
            TakeDamage?.Invoke((h, s, side, damage, hazard) => original(), global::HeroController.instance, source, 0, 1, 1);
        public static void Reset() => TakeDamage = null;
    }
    public static class HealthManager
    {
        public delegate void orig_TakeDamage(global::HealthManager health, HitInstance hit);
        public delegate void orig_ApplyExtraDamage(global::HealthManager health, int damage);
        public static event Action<orig_TakeDamage, global::HealthManager, HitInstance> TakeDamage;
        public static event Action<orig_ApplyExtraDamage, global::HealthManager, int> ApplyExtraDamage;
        public static void Hit(global::HealthManager health, Action original) => TakeDamage?.Invoke((h, i) => original(), health, new HitInstance());
        public static void Extra(global::HealthManager health, Action original) => ApplyExtraDamage?.Invoke((h, i) => original(), health, 5);
        public static void Reset() { TakeDamage = null; ApplyExtraDamage = null; HeroController.Reset(); }
    }
}
namespace Sincroniza.Client.Barrier
{
    public static class BarrierInput { public static void Attach(BarrierClient client) { } }
}

public class NailSlash
{
    public UnityEngine.GameObject gameObject;
    private void OnTriggerEnter2D(UnityEngine.Collider2D target) { }
}

namespace Modding { public static class ModHooks { public static event Action BeforePlayerDeadHook; public static void Die() => BeforePlayerDeadHook?.Invoke(); public static void Reset() => BeforePlayerDeadHook = null; } }

namespace Sincroniza.Client.Barrier
{
    // The real walk moves the knight with the game's movement over a few frames; here it arrives at once,
    // keeping the height, and records where it was sent.
    public sealed class WaitGate
    {
        public string FightId { get; private set; }
        public bool IsSolid { get; private set; }
        public void Show(string fightId, Sincroniza.Core.Bosses.WaitGateSettings settings) => FightId = fightId;
        public void Solid(bool solid) => IsSolid = solid;
        public void Hide() { FightId = null; IsSolid = false; }
        public bool Closing => false;
        public void HideOnceClosed(Sincroniza.Core.Bosses.WaitGateSettings settings) => Hide();
        public void Tick() { }
        /// <summary>The span between the room's gates, set by each test.</summary>
        public static float Left = float.MaxValue, Right = float.MinValue;
        public bool Encloses(UnityEngine.Vector2 position, Sincroniza.Core.Bosses.WaitGateSettings settings) => position.x > Left && position.x < Right;
        public static UnityEngine.Rect? Span(System.Collections.Generic.IList<string> names) =>
            Left < Right ? new UnityEngine.Rect(Left, 0f, Right - Left, 0f) : (UnityEngine.Rect?)null;
        public static UnityEngine.Rect? Area(Sincroniza.Core.Bosses.WaitGateSettings settings) => Span(settings.Gates);
    }
    public sealed class WaitRetreat
    {
        public bool Active { get; private set; }
        public bool Begin(Sincroniza.Core.Bosses.WaitGateSettings gate, System.Func<UnityEngine.Vector2, bool> inside) { Active = true; return true; }
        // The walk back ends on the next frame; where it ends is set by each test.
        public bool Tick() { bool was = Active; Active = false; return was; }
        public void Finish() => Active = false;
        public void CancelCrossing() { }
    }
}

namespace Sincroniza.Client.Hero
{
    public static class HeroLock
    {
        public static bool Locked { get; private set; }
        public static void Lock() => Locked = true;
        public static void Unlock() => Locked = false;
    }
    public static class HeroWalk
    {
        public const float Tolerance = 0.4f;
        public static float? Target { get; private set; }
        public static void Towards(float x)
        {
            Target = x;
            HeroController hero = global::HeroController.instance;
            if (hero != null) hero.transform.position = new UnityEngine.Vector3(x, hero.transform.position.y, hero.transform.position.z);
        }
        public static void Stop() => Target = null;
    }
}

namespace Sincroniza.Client.Barrier
{
    // Physics is not simulated; tests choose whether the knight stands in a boss's waking area.
    public sealed class StartArea
    {
        public static bool Inside;
        public StartArea(string name, string owner) { }
        public bool Holds(UnityEngine.Collider2D knight) => Inside;
    }
}
