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
    private const float SlotHeight = 80, SlotGap = 0;

    // One reference frame keeps the API's default anchors and scaling out of the layout calculations.
    public static readonly MenuBox Screen = new MenuBox(0, 0, 1920, 1080);
    public static readonly MenuBox Title = new MenuBox(0, 40, 1920, 80);
    // The tabs sit under the title: the knight skins and the HUD.
    public static readonly MenuBox KnightTab = new MenuBox(640, 132, 320, 56);
    public static readonly MenuBox HudTab = new MenuBox(960, 132, 320, 56);
    // Left column: the list, with its scroll bar on the column's right edge.
    public static readonly MenuBox List = new MenuBox(250, 300, 620, 560);
    public static readonly MenuBox ScrollTrack = new MenuBox(886, 300, 3, 560);
    // Right column: the preview over the name, the variant between cursors, its count and the credit.
    public static readonly MenuBox Preview = new MenuBox(1030, 300, 640, 340);
    public static readonly MenuBox Name = new MenuBox(1030, 670, 640, 62);
    public static readonly MenuBox Variant = new MenuBox(1030, 736, 640, 52);
    public static readonly MenuBox Count = new MenuBox(1030, 788, 640, 32);
    public static readonly MenuBox Description = new MenuBox(1030, 740, 640, 44);
    public static readonly MenuBox DescriptionWithVariant = new MenuBox(1030, 826, 640, 44);
    // The option to download other players' skins sits under the tabs, one step up from the first row.
    public static readonly MenuBox AutoDownload = new MenuBox(260, 206, 1400, 70);
    public static readonly MenuBox Confirm = new MenuBox(641.6f, 995, 320, 48);
    public static readonly MenuBox Back = new MenuBox(1038.4f, 995, 240, 48);
    // With a skin that names its source, the author's source sits between the two usual actions.
    public static readonly MenuBox ConfirmWithSource = new MenuBox(440, 995, 320, 48);
    public static readonly MenuBox Source = new MenuBox(800, 995, 400, 48);
    public static readonly MenuBox BackWithSource = new MenuBox(1240, 995, 240, 48);
    public static readonly MenuBox PauseTitle = new MenuBox(0, 301, 1920, 74);
    public static readonly MenuBox Dialog = new MenuBox(420, 250, 1080, 560);
    public static readonly MenuBox DialogTitle = new MenuBox(420, 290, 1080, 56);
    public static readonly MenuBox DialogBody = new MenuBox(500, 370, 920, 270);
    public static readonly MenuBox DialogLink = new MenuBox(500, 650, 920, 40);
    public static readonly MenuBox DialogPrimary = new MenuBox(560, 730, 400, 48);
    public static readonly MenuBox DialogSecondary = new MenuBox(990, 730, 380, 48);

    /// <summary>How far the list scrolls when all its slots do not fit; zero when they do.</summary>
    public static float MaxScroll(int slots) => Math.Max(0, Content(slots) - List.Height);

    /// <summary>A slot of the list: a skin, or the note that the site did not answer.</summary>
    public static MenuBox Row(int index, int slots, float scroll)
    {
        if (slots < 1 || index < 0 || index >= slots) throw new ArgumentOutOfRangeException(nameof(index));
        // A short list stays centred.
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

    /// <summary>The scroll after the mouse wheel turned by the given notches; positive notches move up the list.</summary>
    public static float ScrollBy(int slots, float scroll, float notches) =>
        Math.Max(0, Math.Min(MaxScroll(slots), scroll - notches * (SlotHeight + SlotGap)));

    public static MenuBox PauseRow(int index)
    {
        if (index < 0 || index >= 4) throw new ArgumentOutOfRangeException(nameof(index));
        return new MenuBox(560, 452.6f + index * 88.8f, 800, 60);
    }

    public static float Scale(float width, float height) => Math.Min(width / Screen.Width, height / Screen.Height);

    private static float Content(int slots) => slots * SlotHeight + (slots - 1) * SlotGap;
}
