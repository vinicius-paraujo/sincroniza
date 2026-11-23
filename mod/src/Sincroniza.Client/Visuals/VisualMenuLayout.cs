using System;

namespace Sincroniza.Client.Visuals;

internal readonly struct MenuBox
{
    public readonly float X, Y, Width, Height;
    public float Right => X + Width;
    public float Bottom => Y + Height;
    public float CenterX => X + Width / 2;
    public float CenterY => Y + Height / 2;
    public MenuBox(float x, float y, float width, float height)
    {
        X = x; Y = y; Width = width; Height = height;
    }
}

internal static class VisualMenuLayout
{
    private const float SlotHeight = 80, SlotGap = 11.52f;

    // One reference frame keeps the API's default anchors and scaling out of the layout calculations.
    public static readonly MenuBox Screen = new MenuBox(0, 0, 1920, 1080);
    public static readonly MenuBox Title = new MenuBox(0, 46.08f, 1920, 62.4f);
    public static readonly MenuBox List = new MenuBox(153.6f, 153.6f, 483.84f, 792);
    public static readonly MenuBox ScrollTrack = new MenuBox(128, 168, 4, 762);
    public static readonly MenuBox Preview = new MenuBox(1067.28f, 213.6f, 345.6f, 546);
    public static readonly MenuBox Name = new MenuBox(714.0f, 790.32f, 1052.16f, 55.3f);
    public static readonly MenuBox Description = new MenuBox(913.68f, 853.3f, 652.8f, 64);
    // A family shows its variant under the name and moves the credit down.
    public static readonly MenuBox Variant = new MenuBox(714.0f, 846f, 1052.16f, 40);
    public static readonly MenuBox DescriptionWithVariant = new MenuBox(913.68f, 892f, 652.8f, 64);
    public static readonly MenuBox Confirm = new MenuBox(641.6f, 985.92f, 320, 48);
    public static readonly MenuBox Back = new MenuBox(1038.4f, 985.92f, 240, 48);
    // With a community skin selected, the author's source sits between the two usual actions.
    public static readonly MenuBox ConfirmWithSource = new MenuBox(440, 985.92f, 320, 48);
    public static readonly MenuBox Source = new MenuBox(800, 985.92f, 400, 48);
    public static readonly MenuBox BackWithSource = new MenuBox(1240, 985.92f, 240, 48);
    public static readonly MenuBox PauseTitle = new MenuBox(0, 301, 1920, 74);
    public static readonly MenuBox Dialog = new MenuBox(420, 250, 1080, 560);
    public static readonly MenuBox DialogTitle = new MenuBox(420, 290, 1080, 56);
    public static readonly MenuBox DialogBody = new MenuBox(500, 370, 920, 270);
    public static readonly MenuBox DialogLink = new MenuBox(500, 650, 920, 40);
    public static readonly MenuBox DialogPrimary = new MenuBox(560, 730, 400, 48);
    public static readonly MenuBox DialogSecondary = new MenuBox(990, 730, 380, 48);

    /// <summary>How far the list scrolls when all its slots do not fit; zero when they do.</summary>
    public static float MaxScroll(int slots) => Math.Max(0, Content(slots) - List.Height);

    /// <summary>A slot of the list: a skin, the community heading or the empty pack message.</summary>
    public static MenuBox Row(int index, int slots, float scroll)
    {
        if (slots < 1 || index < 0 || index >= slots) throw new ArgumentOutOfRangeException(nameof(index));
        // A short list stays centred, as the menu has always shown the three built-in skins.
        float top = Content(slots) <= List.Height ? List.CenterY - Content(slots) / 2 : List.Y - scroll;
        return new MenuBox(List.X, top + index * (SlotHeight + SlotGap), List.Width, SlotHeight);
    }

    /// <summary>The smallest change of scroll that shows the whole slot.</summary>
    public static float ScrollTo(int index, int slots, float scroll)
    {
        if (MaxScroll(slots) == 0) return 0;
        float top = index * (SlotHeight + SlotGap);
        if (top < scroll) scroll = top;
        else if (top + SlotHeight > scroll + List.Height) scroll = top + SlotHeight - List.Height;
        return Math.Max(0, Math.Min(MaxScroll(slots), scroll));
    }

    public static MenuBox PauseRow(int index)
    {
        if (index < 0 || index >= 4) throw new ArgumentOutOfRangeException(nameof(index));
        return new MenuBox(560, 452.6f + index * 88.8f, 800, 60);
    }

    public static float Scale(float width, float height) => Math.Min(width / Screen.Width, height / Screen.Height);

    private static float Content(int slots) => slots * SlotHeight + (slots - 1) * SlotGap;
}
