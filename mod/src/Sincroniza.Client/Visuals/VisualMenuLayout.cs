using System;

namespace Sincroniza.Client.Visuals {
    internal readonly struct MenuBox {
        public readonly float X, Y, Width, Height;
        public float Right => X + Width;
        public float Bottom => Y + Height;
        public float CenterX => X + Width / 2;
        public float CenterY => Y + Height / 2;
        public MenuBox(float x, float y, float width, float height) {
            X = x; Y = y; Width = width; Height = height;
        }
    }

    internal static class VisualMenuLayout {
        // One reference frame keeps the API's default anchors and scaling out of the layout calculations.
        public static readonly MenuBox Screen = new MenuBox(0, 0, 1920, 1080);
        public static readonly MenuBox Title = new MenuBox(0, 46.08f, 1920, 62.4f);
        public static readonly MenuBox Ornament = new MenuBox(758.4f, 123.84f, 403.2f, 20);
        public static readonly MenuBox List = new MenuBox(153.6f, 153.6f, 483.84f, 792);
        public static readonly MenuBox Preview = new MenuBox(1067.28f, 213.6f, 345.6f, 546);
        public static readonly MenuBox Name = new MenuBox(714.0f, 790.32f, 1052.16f, 55.3f);
        public static readonly MenuBox Description = new MenuBox(913.68f, 853.3f, 652.8f, 64);
        public static readonly MenuBox Confirm = new MenuBox(641.6f, 985.92f, 320, 48);
        public static readonly MenuBox Back = new MenuBox(1038.4f, 985.92f, 240, 48);
        public static readonly MenuBox PauseTitle = new MenuBox(0, 301, 1920, 74);
        public static readonly MenuBox PauseOrnament = new MenuBox(758.4f, 390.36f, 403.2f, 20);

        public static MenuBox Row(int index, int count) {
            if (count < 1 || count > 3 || index < 0 || index >= count) throw new ArgumentOutOfRangeException(nameof(index));
            const float height = 80, gap = 11.52f;
            var top = List.CenterY - (count * height + (count - 1) * gap) / 2;
            return new MenuBox(List.X, top + index * (height + gap), List.Width, height);
        }

        public static MenuBox PauseRow(int index) {
            if (index < 0 || index >= 4) throw new ArgumentOutOfRangeException(nameof(index));
            return new MenuBox(560, 452.6f + index * 88.8f, 800, 60);
        }

        public static float Scale(float width, float height) => Math.Min(width / Screen.Width, height / Screen.Height);
    }
}
