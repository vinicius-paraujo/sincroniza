namespace Sincroniza.Core.Bosses
{
    /// <summary>An object posing as a knight, by the scene it stands in and its name there.</summary>
    public sealed class MimicSpot
    {
        public string Scene { get; set; }
        public string Object { get; set; }

        /// <summary>The key the server draws by, the same in every game.</summary>
        public string Key => Scene + "/" + Object;
    }
}
