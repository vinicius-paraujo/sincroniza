using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Sincroniza.GameFiles.Tests
{
    public class SpectatorFadeTests
    {
        [GameIndexTheory]
        [InlineData("Sincroniza.Client.Spectating.SpectatorClient")]
        public void Departure_fade_consumes_the_native_bench_respawn_event(string clientType)
        {
            var path = typeof(GameIndex).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Single(attribute => attribute.Key == "ClientAssembly").Value;
            using (var assembly = AssemblyDefinition.ReadAssembly(path))
            {
                var routine = assembly.MainModule.Types.Single(type => type.FullName == clientType)
                    .NestedTypes.Single(type => type.Name.StartsWith("<Leave>"));
                var instructions = routine.Methods.Single(method => method.Name == "MoveNext").Body.Instructions;
                var call = instructions.Single(instruction => instruction.Operand is MethodReference method
                    && method.DeclaringType.Name == "CameraController" && method.Name == "FadeOut");
                var fade = call.Previous.OpCode.Code == Code.Ldc_I4_1 ? "RESPAWN FADE" : "FADE OUT";
                var fsm = JObject.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(GameIndex.Path), "camera-fade.json")));
                var state = "Normal";
                // Replay both fade completion signals and the actual native room/respawn protocol.
                foreach (var evt in new[] { fade, "FADE OUT COMPLETE", "RESPAWN FADE OUT COMPLETE", "BLACK",
                    "FINISHED", "LEVEL LOADED", "RESPAWN", "FADE IN COMPLETE" })
                {
                    var local = fsm["states"].Single(entry => (string)entry["name"] == state)["transitions"];
                    var edge = fsm["globalTransitions"].Concat(local).FirstOrDefault(entry => (string)entry[0] == evt);
                    if (edge != null) state = (string)edge[1];
                }
                Assert.True(state == "Normal", $"The bench sends RESPAWN, but {fade} left the camera in {state}.");
            }
        }
    }
}
