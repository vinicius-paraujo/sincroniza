namespace Sincroniza.Client.Visuals;

/// <summary>
/// The only existence test the visuals use for game objects. The game destroys its interface and its bodies while C#
/// references to them remain; Unity's equality treats a destroyed object as null, which the ?. and ?? operators skip.
/// </summary>
internal static class LiveObject
{
    public static bool Exists(UnityEngine.Object value) => value != null;
}
