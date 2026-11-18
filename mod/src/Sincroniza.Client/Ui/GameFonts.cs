using System.Linq;
using UnityEngine;

namespace Sincroniza.Client.Ui
{
    /// <summary>
    /// The game's own fonts, taken from memory at run time and never shipped with the mod.
    /// </summary>
    public static class GameFonts
    {
        private static Font _title;
        private static Font _body;

        /// <summary>The font of area names and titles.</summary>
        public static Font Title => _title ? _title : _title = Find("TrajanPro-Bold", "TrajanPro-Regular");

        /// <summary>The font of descriptions and dialogue.</summary>
        public static Font Body => _body ? _body : _body = Find("Perpetua", "perpetua");

        private static Font Find(params string[] names)
        {
            var fonts = Resources.FindObjectsOfTypeAll<Font>();
            return names.Select(name => fonts.FirstOrDefault(font => font.name == name)).FirstOrDefault(font => font)
                   ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
    }
}
