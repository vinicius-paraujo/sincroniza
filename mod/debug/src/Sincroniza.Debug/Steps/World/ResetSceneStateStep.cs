using System.Linq;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Clears, in memory only, what a room remembers about some of its objects, such as a finished battle,
    /// so those objects behave as on a first visit. Saving is off during scenarios.
    /// Without object ids, everything the room remembers is cleared, including walls the player opened.
    /// </summary>
    public sealed class ResetSceneStateStep : IStep
    {
        private readonly string _scene;
        private readonly string[] _ids;
        private string _result;

        public ResetSceneStateStep(string scene, string[] ids)
        {
            _scene = scene;
            _ids = ids;
        }

        public string Description => _ids.Length == 0
            ? $"reset everything {_scene} remembers"
            : $"reset {string.Join(", ", _ids)} in {_scene}";

        public void Start()
        {
            var data = SceneData.instance;
            var known = data.persistentBoolItems.Where(item => item.sceneName == _scene).Select(item => item.id)
                .Concat(data.persistentIntItems.Where(item => item.sceneName == _scene).Select(item => item.id))
                .ToList();

            bool Matches(string scene, string id) => scene == _scene && (_ids.Length == 0 || _ids.Contains(id));
            var cleared = data.persistentBoolItems.RemoveAll(item => Matches(item.sceneName, item.id))
                          + data.persistentIntItems.RemoveAll(item => Matches(item.sceneName, item.id));

            // Listing what the room remembered helps choose the ids for the next scenario.
            _result = $"{cleared} cleared; remembered: {string.Join(", ", known.ToArray())}";
        }

        public StepResult Poll() => StepResult.Succeeded(_result);
    }
}
