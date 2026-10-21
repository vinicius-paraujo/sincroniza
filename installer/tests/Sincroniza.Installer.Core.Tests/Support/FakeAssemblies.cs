using System;
using Mono.Cecil;

namespace Sincroniza.Installer.Core.Tests.Support
{
    /// <summary>
    /// Builds tiny assemblies that only declare the constants the installer reads,
    /// so tests never depend on the real game or Modding API binaries.
    /// </summary>
    internal static class FakeAssemblies
    {
        public static void GameAssembly(string path, string gameVersion, int? apiVersion)
        {
            using (var assembly = Create("Assembly-CSharp"))
            {
                AddConstant(assembly.MainModule, "", "Constants", "GAME_VERSION", gameVersion);
                if (apiVersion.HasValue)
                {
                    AddConstant(assembly.MainModule, "Modding", "ModHooks", "_modVersion", apiVersion.Value);
                }

                assembly.Write(path);
            }
        }

        public static void HkmpAssembly(string path, string version)
        {
            using (var assembly = Create("HKMP"))
            {
                AddConstant(assembly.MainModule, "Hkmp", "Version", "String", version);
                assembly.Write(path);
            }
        }

        private static AssemblyDefinition Create(string name) =>
            AssemblyDefinition.CreateAssembly(new AssemblyNameDefinition(name, new Version(0, 0)), name, ModuleKind.Dll);

        private static void AddConstant(ModuleDefinition module, string ns, string typeName, string field, object value)
        {
            var type = new TypeDefinition(ns, typeName, TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed,
                module.TypeSystem.Object);
            var fieldType = value is string ? module.TypeSystem.String : module.TypeSystem.Int32;
            type.Fields.Add(new FieldDefinition(field, FieldAttributes.Public | FieldAttributes.Static | FieldAttributes.Literal | FieldAttributes.HasDefault, fieldType)
            {
                Constant = value
            });
            module.Types.Add(type);
        }
    }
}
