using System;
using System.IO;
using System.Linq;
using Mono.Cecil;

namespace Sincroniza.Installer.Core.Reading
{
    /// <summary>
    /// Reads constants from metadata instead of loading the assembly: loading would run nothing,
    /// but reflection-only loading of the game assembly fails on its netstandard dependency.
    /// </summary>
    public static class AssemblyConstants
    {
        public static object Read(string assemblyPath, string typeName, string fieldName) =>
            WithModule(assemblyPath, module => module.GetType(typeName)?
                .Fields.FirstOrDefault(f => f.Name == fieldName && f.HasConstant)?.Constant);

        public static bool HasType(string assemblyPath, string typeName) =>
            WithModule(assemblyPath, module => module.GetType(typeName) != null) as bool? ?? false;

        private static object WithModule(string path, Func<ModuleDefinition, object> read)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                // Reading from memory keeps the file unlocked, so it can be replaced right after inspection.
                using (var memory = new MemoryStream(File.ReadAllBytes(path)))
                using (var module = ModuleDefinition.ReadModule(memory))
                {
                    return read(module);
                }
            }
            catch (BadImageFormatException)
            {
                return null;
            }
        }
    }
}
