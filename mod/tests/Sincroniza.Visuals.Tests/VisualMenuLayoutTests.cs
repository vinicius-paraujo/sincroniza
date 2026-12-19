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
            MenuBox row = VisualMenuLayout.Row(i, count, 0);
            Assert.True(row.X >= VisualMenuLayout.List.X && row.Right <= VisualMenuLayout.List.Right);
            Assert.True(row.Y >= VisualMenuLayout.List.Y && row.Bottom <= VisualMenuLayout.List.Bottom);
            boxes.Add(row);
        }
        Assert.Equal(VisualMenuLayout.List.CenterY,
            (VisualMenuLayout.Row(0, count, 0).Y + VisualMenuLayout.Row(count - 1, count, 0).Bottom) / 2, 2);
        AssertDisjointAndContained(boxes);
        Assert.True(VisualMenuLayout.Name.Y - VisualMenuLayout.Preview.Bottom >= 30);
        Assert.True(VisualMenuLayout.Confirm.Y - VisualMenuLayout.Description.Bottom >= 60);
    }

    [Fact]
    public void The_mouse_wheel_moves_a_long_list_one_slot_per_notch_and_stops_at_both_ends()
    {
        const int slots = 92;
        float max = VisualMenuLayout.MaxScroll(slots);
        float down = VisualMenuLayout.ScrollBy(slots, 0, -1);
        Assert.True(down > 0);
        Assert.Equal(down * 2, VisualMenuLayout.ScrollBy(slots, down, -1), 2);
        Assert.Equal(0, VisualMenuLayout.ScrollBy(slots, down, 3), 2);
        Assert.Equal(max, VisualMenuLayout.ScrollBy(slots, max, -1), 2);
        Assert.Equal(0, VisualMenuLayout.ScrollBy(4, 0, -1), 2);
    }

    [Fact]
    public void A_long_list_scrolls_to_show_every_slot_whole_inside_the_list()
    {
        const int slots = 16;
        Assert.True(VisualMenuLayout.MaxScroll(slots) > 0);
        float scroll = 0;
        for (int i = 0; i < slots; i++)
        {
            scroll = VisualMenuLayout.ScrollTo(i, slots, scroll);
            MenuBox row = VisualMenuLayout.Row(i, slots, scroll);
            Assert.True(row.Y >= VisualMenuLayout.List.Y - 0.01f && row.Bottom <= VisualMenuLayout.List.Bottom + 0.01f, $"Slot {i} is clipped.");
        }
        Assert.Equal(VisualMenuLayout.MaxScroll(slots), scroll, 2);
        Assert.Equal(0, VisualMenuLayout.ScrollTo(0, slots, scroll), 2);
    }

    [Fact]
    public void The_source_action_and_the_dialog_fit_without_overlapping()
    {
        AssertDisjointAndContained(new List<MenuBox> {
            VisualMenuLayout.ConfirmWithSource, VisualMenuLayout.Source, VisualMenuLayout.BackWithSource,
            VisualMenuLayout.Description, VisualMenuLayout.ScrollTrack, VisualMenuLayout.List,
        });
        AssertDisjointAndContained(new List<MenuBox> {
            VisualMenuLayout.DialogTitle, VisualMenuLayout.DialogBody, VisualMenuLayout.DialogLink,
            VisualMenuLayout.DialogPrimary, VisualMenuLayout.DialogSecondary,
        });
        foreach (MenuBox inside in new[] { VisualMenuLayout.DialogTitle, VisualMenuLayout.DialogBody, VisualMenuLayout.DialogPrimary, VisualMenuLayout.DialogSecondary })
            Assert.True(inside.X >= VisualMenuLayout.Dialog.X && inside.Right <= VisualMenuLayout.Dialog.Right
                && inside.Y >= VisualMenuLayout.Dialog.Y && inside.Bottom <= VisualMenuLayout.Dialog.Bottom);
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
