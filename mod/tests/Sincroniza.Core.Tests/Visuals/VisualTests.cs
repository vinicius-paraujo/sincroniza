using System;
using Sincroniza.Core.Visuals;
using Xunit;

namespace Sincroniza.Core.Tests.Visuals;

public class VisualTests
{
    [Theory]
    [InlineData(4096, 4096)]
    [InlineData(512, 1024)]
    public void Native_atlas_sizes_accept_eight_bit_rgba(int width, int height)
    {
        Assert.True(AtlasHeader.Matches(Header(width, height), width, height));
    }

    [Theory]
    [InlineData(4096, 4096, 4096, 4096)]
    [InlineData(4088, 4088, 4096, 4096)]
    [InlineData(2048, 2048, 4096, 4096)]
    [InlineData(256, 512, 512, 1024)]
    public void Sheets_scaled_down_in_the_native_proportion_fit(int width, int height, int nativeWidth, int nativeHeight)
    {
        Assert.True(AtlasHeader.Fits(Header(width, height), nativeWidth, nativeHeight));
    }

    [Theory]
    [InlineData(4096, 4088, 4096, 4096)]
    [InlineData(8192, 8192, 4096, 4096)]
    [InlineData(2040, 2040, 4096, 4096)]
    [InlineData(512, 1024, 4096, 4096)]
    [InlineData(1024, 512, 512, 1024)]
    public void Reshaped_oversized_or_tiny_sheets_do_not_fit(int width, int height, int nativeWidth, int nativeHeight)
    {
        Assert.False(AtlasHeader.Fits(Header(width, height), nativeWidth, nativeHeight));
    }

    [Theory]
    [InlineData(8, 2)]
    [InlineData(8, 3)]
    [InlineData(16, 6)]
    public void Unsupported_pixel_formats_are_rejected(byte depth, byte color)
    {
        byte[] header = Header(4096, 4096);
        header[24] = depth; header[25] = color;
        Assert.False(AtlasHeader.Matches(header, 4096, 4096));
    }

    [Fact]
    public void Missing_truncated_or_non_png_art_is_rejected_before_decoding()
    {
        Assert.False(AtlasHeader.Matches(null, 4096, 4096));
        Assert.False(AtlasHeader.Matches(new byte[32], 4096, 4096));
        byte[] header = Header(4096, 4096);
        header[0] = 0;
        Assert.False(AtlasHeader.Matches(header, 4096, 4096));
    }

    [Fact]
    public void A_late_join_snapshot_keeps_both_players_choices_and_excludes_departed_players()
    {
        var roster = new VisualRoster();
        roster.Set(1, Bobao, SkinChoice.Default, 1);
        roster.Set(2, Patriot, SkinChoice.Default, 2);
        Assert.Equal(Bobao, roster.Players[1].Visual);
        Assert.Equal(Patriot, roster.Players[2].Visual);
        roster.Remove(1);
        Assert.Single(roster.Players);
        Assert.Equal(SkinChoice.Default, roster.Get(1));
    }

    [Fact]
    public void A_skin_pack_choice_is_kept_even_where_the_pack_is_missing()
    {
        // The server never has the pack; each game decides whether it can draw the skin.
        var roster = new VisualRoster();
        roster.Set(1, Bobao, SkinChoice.Default, 1);
        Assert.True(roster.Set(1, new SkinChoice(65535, 12), SkinChoice.Default, 2));
        Assert.Equal(new SkinChoice(65535, 12), roster.Get(1));
    }

    [Fact]
    public void Reconnecting_does_not_reuse_the_previous_sessions_player_ids()
    {
        var roster = new VisualRoster();
        roster.Set(1, Patriot, SkinChoice.Default, 1);
        roster.Clear();
        Assert.Empty(roster.Players);
        Assert.Equal(SkinChoice.Default, roster.Get(1));
        Assert.True(roster.Set(1, SkinChoice.Default, SkinChoice.Default, 0));
        Assert.Equal(SkinChoice.Default, roster.Get(1));
    }

    [Fact]
    public void A_late_snapshot_cannot_undo_a_more_recent_choice()
    {
        var roster = new VisualRoster();
        roster.Set(1, Patriot, SkinChoice.Default, 20);
        Assert.False(roster.Set(1, Bobao, SkinChoice.Default, 19));
        Assert.False(roster.Set(1, SkinChoice.Default, SkinChoice.Default, 20));
        Assert.Equal(Patriot, roster.Get(1));
        Assert.True(roster.Set(1, SkinChoice.Default, SkinChoice.Default, 21));
    }

    [Fact]
    public void Choice_order_survives_the_sequence_counter_wrapping()
    {
        var roster = new VisualRoster();
        roster.Set(1, Bobao, SkinChoice.Default, uint.MaxValue);
        Assert.True(roster.Set(1, Patriot, SkinChoice.Default, 0));
        Assert.False(roster.Set(1, Bobao, SkinChoice.Default, uint.MaxValue));
        Assert.Equal(Patriot, roster.Get(1));
    }

    private static readonly SkinChoice Bobao = new SkinChoice(1, 1);
    private static readonly SkinChoice Patriot = new SkinChoice(2, 1);

    private static byte[] Header(int width, int height)
    {
        byte[] bytes = new byte[33];
        Array.Copy(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82 }, bytes, 16);
        for (int i = 0; i < 4; i++)
        {
            bytes[16 + i] = (byte)(width >> ((3 - i) * 8));
            bytes[20 + i] = (byte)(height >> ((3 - i) * 8));
        }
        bytes[24] = 8; bytes[25] = 6;
        return bytes;
    }
}
