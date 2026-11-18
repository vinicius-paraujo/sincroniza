using System.Collections;
using System.Linq;
using System.Reflection;
using Modding;
using Sincroniza.Debug.Core;

namespace Sincroniza.Debug.Steps
{
    /// <summary>
    /// Writes, on the hosting copy, the room and scene host role the server holds for each player. Copies on the
    /// same machine overwrite each other's ModLog, so the report is the only place the server's view survives.
    /// </summary>
    public sealed class ServerRoomsStep : IStep
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public string Description => "record the server's rooms and scene hosts";

        public void Start() { }

        public StepResult Poll()
        {
            var game = Field(ModHooks.GetMod("HKMP"), "_gameManager");
            var players = (IDictionary)Field(Field(game, "ServerManager"), "_playerData");
            var rooms = players.Values.Cast<object>().Select(player =>
                $"{Property(player, "Username")} in {Property(player, "CurrentScene")}{((bool)Property(player, "IsSceneHost") ? " (host)" : "")}");
            return StepResult.Succeeded(string.Join("; ", rooms.ToArray()));
        }

        private static object Field(object owner, string name)
        {
            for (var type = owner.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(name, Instance);
                if (field != null) return field.GetValue(owner);
            }

            throw new ScenarioException($"HKMP has no field {owner.GetType().Name}.{name}.");
        }

        private static object Property(object owner, string name) =>
            owner.GetType().GetProperty(name, Instance)?.GetValue(owner, null)
            ?? throw new ScenarioException($"HKMP has no property {owner.GetType().Name}.{name}.");
    }
}
