using System.Collections.Generic;

namespace Sincroniza.Core.Bosses.Retreat
{
    /// <summary>Fights that share how they begin, wait and end, named by the one they are checked against.</summary>
    public sealed class FightFamily
    {
        public string Key { get; set; }
        public string BaseCase { get; set; }
        public List<string> Members { get; set; } = new List<string>();
    }
}
