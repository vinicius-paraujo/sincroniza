using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Sincroniza.GameFiles.Tests
{
    public class BossWaitScenariosMatchGameTests
    {
        private static string Managed => typeof(GameIndex).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "GameManaged").Value;
        public static IEnumerable<object[]> Scenarios() => Directory.GetFiles(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Scenarios"), "*.json", SearchOption.AllDirectories)
            .Select(path => new object[] { path.Substring(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Scenarios").Length + 1) });
        [GameIndexTheory]
        [InlineData("DamageEnemies", "DoDamage")]
        public void Native_damage_dispatch_includes_the_waking_event_before_health_damage(string typeName, string methodName)
        {
            using (var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(Managed, "Assembly-CSharp.dll")))
            {
                var method = assembly.MainModule.Types.Single(type => type.Name == typeName).Methods.Single(entry => entry.Name == methodName);
                var instructions = method.Body.Instructions;
                var wake = instructions.ToList().FindIndex(instruction => instruction.OpCode.Name == "ldstr" && (string)instruction.Operand == "TAKE DAMAGE");
                var hit = instructions.ToList().FindIndex(instruction => instruction.Operand is MethodReference called && called.DeclaringType.Name == "HitTaker" && called.Name == "Hit");
                Assert.True(wake >= 0 && hit > wake, "The synthetic nail must enter the complete native wake/damage chain.");
            }
        }

        [GameIndexTheory]
        [InlineData("NailSlash", "OnTriggerEnter2D")]
        public void Real_nail_contact_has_a_separate_entry_point_from_DamageEnemies(string typeName, string methodName)
        {
            using (var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(Managed, "Assembly-CSharp.dll")))
            {
                var method = assembly.MainModule.Types.Single(type => type.Name == typeName).Methods.Single(entry => entry.Name == methodName);
                Assert.False(method.IsStatic); Assert.False(method.IsPublic);
                Assert.Equal("UnityEngine.Collider2D", Assert.Single(method.Parameters).ParameterType.FullName);
                Assert.DoesNotContain(method.Body.Instructions, instruction => instruction.Operand is MethodReference called
                    && called.DeclaringType.Name == "DamageEnemies" && called.Name == "DoDamage");
            }
        }

        [GameIndexTheory]
        [MemberData(nameof(Scenarios))]
        public void Every_fixture_field_has_its_native_type_before_the_game_starts(string name)
        {
            using (var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(Managed, "Assembly-CSharp.dll")))
            {
                var fields = assembly.MainModule.Types.Single(type => type.Name == "PlayerData").Fields.ToDictionary(field => field.Name, field => field.FieldType.FullName);
                var steps = JObject.Parse(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Scenarios", name)))["steps"];
                foreach (var step in steps)
                {
                    var args = step["args"];
                    if (args == null) continue;
                    foreach (var field in Split((string)args["falseFields"]))
                        Assert.True(fields.TryGetValue(field, out var type) && type == "System.Boolean", name + ": boolean " + field);
                    foreach (var pair in Split((string)args["intFields"]))
                    {
                        var field = pair.Split('=')[0].Trim();
                        Assert.True(fields.TryGetValue(field, out var type) && type == "System.Int32", name + ": integer " + field);
                    }
                }
            }
        }
        [GameIndexTheory]
        [InlineData("HutongGames.PlayMaker.FsmState", "OnEnter", 0)]
        [InlineData("HutongGames.PlayMaker.Fsm", "ProcessEvent", 2)]
        public void Native_hook_entry_points_have_the_expected_public_void_signature(string typeName, string methodName, int parameters)
        {
            using (var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(Managed, "PlayMaker.dll")))
            {
                var type = assembly.MainModule.Types.Single(entry => entry.FullName == typeName);
                var method = Assert.Single(type.Methods, entry => entry.Name == methodName && entry.Parameters.Count == parameters);
                Assert.True(method.IsPublic); Assert.False(method.IsStatic); Assert.Equal("System.Void", method.ReturnType.FullName);
            }
        }
        private static IEnumerable<string> Split(string value) => string.IsNullOrEmpty(value) ? Enumerable.Empty<string>()
            : value.Split(',').Select(item => item.Trim());
    }
}
