using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Sincroniza.Client.Ui;

/// <summary>
/// The pointer the game draws on each side of a selected menu option. It is read from the installed game at
/// run time, so the mod ships no copy of the artwork.
/// </summary>
public static class MenuPointer
{
    // The last frame of the pointer's opening animation, where it rests while an option is selected.
    private const string SpriteName = "main_menu_pointer_anim0010";
    private const float SpriteWidth = 99f;
    private const float SpriteHeight = 72f;
    // The sprite has empty space around the drawing, so sizes are given for what the player sees.
    private const float DrawnWidth = 79f;

    private static Sprite s_sprite;

    private static Sprite Sprite => s_sprite ? s_sprite : s_sprite = Resources.FindObjectsOfTypeAll<Sprite>()
        .FirstOrDefault(sprite => sprite.name == SpriteName);

    /// <summary>A pointer facing left (-1) or right (1), <paramref name="width"/> wide on the reference screen.</summary>
    public static Image Create(Transform parent, string name, int direction, float width, Vector2 position)
    {
        float scale = width / DrawnWidth;
        Image pointer = UiFactory.Image(parent, name, null, Palette.Amber, position, new Vector2(SpriteWidth, SpriteHeight) * scale);
        // The game's drawing faces left.
        pointer.rectTransform.localScale = new Vector3(-direction, 1, 1);
        Load(pointer);
        return pointer;
    }

    /// <summary>Gives the pointer its drawing if the game had not loaded it when the pointer was created.</summary>
    public static void Load(Image pointer)
    {
        if (pointer.sprite == null) pointer.sprite = Sprite;
        // An image without a sprite would be a solid square.
        pointer.enabled = pointer.sprite != null;
    }
}
