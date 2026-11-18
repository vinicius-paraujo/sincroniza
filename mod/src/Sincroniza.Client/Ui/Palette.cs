using UnityEngine;

namespace Sincroniza.Client.Ui
{
    /// <summary>
    /// The Sincroniza colours used inside the game.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Amber = Hex(0xEB, 0xB2, 0x3C);
        public static readonly Color Brown = Hex(0x67, 0x4E, 0x2E);
        public static readonly Color DarkBrown = Hex(0x2B, 0x21, 0x17);
        public static readonly Color LilacWhite = Hex(0xED, 0xE5, 0xED);

        private static Color Hex(byte r, byte g, byte b) => new Color32(r, g, b, 255);
    }
}
