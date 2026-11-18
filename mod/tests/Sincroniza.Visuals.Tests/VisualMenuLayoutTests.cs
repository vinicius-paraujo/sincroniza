using System.Collections.Generic;
using Sincroniza.Client.Visuals;
using Xunit;

namespace Sincroniza.Visuals.Tests;

public class VisualMenuLayoutTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Every_available_list_is_centred_and_separated_from_the_preview_and_footer(int count)
    {
        var boxes = new List<MenuBox> {
            VisualMenuLayout.Title, VisualMenuLayout.Preview,
            VisualMenuLayout.Name, VisualMenuLayout.Description, VisualMenuLayout.Confirm, VisualMenuLayout.Back,
        };
        for (int i = 0; i < count; i++)
        {
            MenuBox row = VisualMenuLayout.Row(i, count);
            Assert.True(row.X >= VisualMenuLayout.List.X && row.Right <= VisualMenuLayout.List.Right);
            Assert.True(row.Y >= VisualMenuLayout.List.Y && row.Bottom <= VisualMenuLayout.List.Bottom);
            boxes.Add(row);
        }
        Assert.Equal(VisualMenuLayout.List.CenterY,
            (VisualMenuLayout.Row(0, count).Y + VisualMenuLayout.Row(count - 1, count).Bottom) / 2, 2);
        AssertDisjointAndContained(boxes);
        Assert.True(VisualMenuLayout.Name.Y - VisualMenuLayout.Preview.Bottom >= 30);
        Assert.True(VisualMenuLayout.Confirm.Y - VisualMenuLayout.Description.Bottom >= 60);
    }

    [Fact]
    public void Four_pause_options_fit_below_the_title_without_overlapping()
    {
        var boxes = new List<MenuBox> { VisualMenuLayout.PauseTitle };
        for (int i = 0; i < 4; i++) boxes.Add(VisualMenuLayout.PauseRow(i));
        AssertDisjointAndContained(boxes);
        for (int i = 1; i < 4; i++)
            Assert.True(VisualMenuLayout.PauseRow(i).Y - VisualMenuLayout.PauseRow(i - 1).Bottom >= 28);
    }

    [Theory]
    [InlineData(1280, 720)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    [InlineData(3840, 2160)]
    [InlineData(1920, 1200)]
    [InlineData(2560, 1080)]
    public void Scaling_keeps_the_same_composition_inside_the_canvas(float width, float height)
    {
        float scale = VisualMenuLayout.Scale(width, height);
        Assert.True(scale > 0);
        Assert.True(VisualMenuLayout.Screen.Width * scale <= width + 0.01f);
        Assert.True(VisualMenuLayout.Screen.Height * scale <= height + 0.01f);
    }

    private static void AssertDisjointAndContained(IReadOnlyList<MenuBox> boxes)
    {
        for (int i = 0; i < boxes.Count; i++)
        {
            MenuBox box = boxes[i];
            Assert.True(box.X >= 0 && box.Y >= 0 && box.Right <= 1920 && box.Bottom <= 1080);
            for (int j = i + 1; j < boxes.Count; j++)
            {
                MenuBox other = boxes[j];
                Assert.True(box.Right <= other.X || other.Right <= box.X || box.Bottom <= other.Y || other.Bottom <= box.Y,
                    $"Regions {i} and {j} overlap.");
            }
        }
    }
}
