using System;
using System.IO;
using System.Reflection;
using MonoMod.RuntimeDetour;
using UnityEngine;

namespace Sincroniza.Debug;

/// <summary>
/// Copies every mod log line into a file beside this copy of the game. The copies share one save folder, so
/// they write the same mod log and their lines cannot be told apart there.
/// </summary>
internal static class CopyLog
{
    private static Hook s_hook;
    private static StreamWriter s_writer;

    public static void Install()
    {
        if (s_hook != null) return;
        MethodInfo write = typeof(Modding.Logger).GetMethod("WriteToFile", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (write == null) return;
        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "ModLog-copy.txt");
        s_writer = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
        s_hook = new Hook(write, typeof(CopyLog).GetMethod(nameof(Write), BindingFlags.Static | BindingFlags.NonPublic));
    }

    private static void Write(Action<string, Modding.LogLevel> orig, string text, Modding.LogLevel level)
    {
        orig(text, level);
        try { s_writer?.Write($"{DateTime.Now:HH:mm:ss.fff} {text}"); }
        catch (Exception) { }
    }
}
