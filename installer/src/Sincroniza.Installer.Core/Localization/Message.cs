using System.Linq;

namespace Sincroniza.Installer.Core.Localization
{
    /// <summary>
    /// A user-facing text kept as a key plus arguments, so it is rendered in whatever language
    /// is active when it is displayed, not when it was produced.
    /// </summary>
    public sealed class Message
    {
        public Message(string key, params object[] args)
        {
            Key = key;
            Args = args ?? new object[0];
        }

        public string Key { get; }
        public object[] Args { get; }

        public override string ToString() => Localizer.Get(Key, Args.Select(Render).ToArray());

        private static object Render(object arg) => arg is Message nested ? nested.ToString() : arg;
    }
}
