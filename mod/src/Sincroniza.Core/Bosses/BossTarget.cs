using System.Collections.Generic;

namespace Sincroniza.Core.Bosses
{
    public sealed class BossTarget
    {
        public string Object { get; set; }
        public string Fsm { get; set; }
        public List<string> Variables { get; set; } = new List<string>();
        public List<string> SelectStates { get; set; } = new List<string>();
    }
}
