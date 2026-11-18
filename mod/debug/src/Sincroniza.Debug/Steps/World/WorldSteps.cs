using System.Collections.Generic;
using HutongGames.PlayMaker;
using Sincroniza.Debug.Core;
using UnityEngine;

namespace Sincroniza.Debug.Steps
{
    // Places a red marker on the map at a fixed point, as the map's marker menu does.
    public sealed class AddMapMarkerStep : IStep
    {
        internal static readonly Vector3 Point = new Vector3(123f, 45f, 0f);

        public string Description => "place a red map marker";

        public void Start() => PlayerData.instance.GetVariable<List<Vector3>>("placedMarkers_r").Add(Point);

        public StepResult Poll() => StepResult.Succeeded();
    }

    public sealed class ExpectMapMarkerStep : IStep
    {
        public string Description => "expect the red map marker placed by another player";

        public void Start() { }

        public StepResult Poll() => PlayerData.instance.GetVariable<List<Vector3>>("placedMarkers_r").Contains(AddMapMarkerStep.Point)
            ? StepResult.Succeeded()
            : StepResult.Waiting("marker not received");
    }

    // Changes the saved state of a room object in the current scene, such as a lever or a breakable wall,
    // through the "Activated" variable of its FSM, which HKMP watches.
    public sealed class SetRoomObjectStep : IStep
    {
        private readonly string _object;
        private readonly bool _value;

        public SetRoomObjectStep(string obj, bool value)
        {
            _object = obj;
            _value = value;
        }

        public string Description => $"set {_object} to {_value}";

        public void Start() { }

        public StepResult Poll()
        {
            FsmBool activated = RoomObject.Activated(_object);
            if (activated == null) return StepResult.Waiting($"{_object} not in the room");
            activated.Value = _value;
            return StepResult.Succeeded();
        }
    }

    public sealed class ExpectRoomObjectStep : IStep
    {
        private readonly string _object;
        private readonly bool _value;

        public ExpectRoomObjectStep(string obj, bool value)
        {
            _object = obj;
            _value = value;
        }

        public string Description => $"expect {_object} to be {_value}";

        public void Start() { }

        public StepResult Poll()
        {
            FsmBool activated = RoomObject.Activated(_object);
            return activated != null && activated.Value == _value
                ? StepResult.Succeeded()
                : StepResult.Waiting($"{_object} is {(activated == null ? "absent" : activated.Value.ToString())}");
        }
    }

    internal static class RoomObject
    {
        public static HutongGames.PlayMaker.FsmBool Activated(string name)
        {
            foreach (PlayMakerFSM fsm in Object.FindObjectsOfType<PlayMakerFSM>())
            {
                if (fsm.gameObject.name != name) continue;
                FsmBool activated = fsm.FsmVariables.FindFsmBool("Activated");
                if (activated != null) return activated;
            }

            return null;
        }
    }
}

namespace Sincroniza.Debug.Steps
{
    // Writes a room object's state straight into the game's scene memory, as if the object had changed there.
    public sealed class SetSceneStateStep : IStep
    {
        private readonly string _scene;
        private readonly string _id;
        private readonly bool _value;

        public SetSceneStateStep(string scene, string id, bool value)
        {
            _scene = scene;
            _id = id;
            _value = value;
        }

        public string Description => $"set {_scene} / {_id} to {_value} in scene memory";

        public void Start() => SceneData.instance.SaveMyState(new PersistentBoolData
        {
            sceneName = _scene,
            id = _id,
            activated = _value,
            semiPersistent = true,
        });

        public StepResult Poll() => StepResult.Succeeded();
    }

    // Waits until a room object's state in scene memory is the expected one; a missing entry counts as false.
    public sealed class ExpectSceneStateStep : IStep
    {
        private readonly string _scene;
        private readonly string _id;
        private readonly bool _value;

        public ExpectSceneStateStep(string scene, string id, bool value)
        {
            _scene = scene;
            _id = id;
            _value = value;
        }

        public string Description => $"expect {_scene} / {_id} to be {_value} in scene memory";

        public void Start() { }

        public StepResult Poll()
        {
            PersistentBoolData data = SceneData.instance.FindMyState(new PersistentBoolData { sceneName = _scene, id = _id });
            bool value = data != null && data.activated;
            return value == _value ? StepResult.Succeeded() : StepResult.Waiting($"state {value}");
        }
    }

    // Rests the way a bench does: the game's own reset of semi-persistent room objects.
    public sealed class RestStep : IStep
    {
        public string Description => "rest at a bench";

        public void Start() => GameManager.instance.ResetSemiPersistentItems();

        public StepResult Poll() => StepResult.Succeeded();
    }

    // Saves the way a bench does, with saving switched back on, to see which slot a player's game writes.
    public sealed class SaveGameStep : IStep
    {
        private bool _done;
        private bool _ok;

        public string Description => "save the game as a bench does";

        public void Start()
        {
            GameManager game = GameManager.instance;
            game.gameConfig.disableSaveGame = false;
            game.SaveGame(ok => { _ok = ok; _done = true; });
        }

        public StepResult Poll() => _done
            ? (_ok ? StepResult.Succeeded($"saved to profile {GameManager.instance.profileID}") : StepResult.Failed($"save to profile {GameManager.instance.profileID} failed"))
            : StepResult.Waiting($"saving to profile {GameManager.instance.profileID}");
    }
}
