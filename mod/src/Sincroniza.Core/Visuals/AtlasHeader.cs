namespace Sincroniza.Core.Visuals;

public static class AtlasHeader
{
    private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };

    // Check dimensions before decoding: resized atlases would silently crop the wrong animation frames.
    public static bool Matches(byte[] png, int width, int height)
    {
        if (png == null || png.Length < 33) return false;
        for (int i = 0; i < Signature.Length; i++) if (png[i] != Signature[i]) return false;
        return Int32(png, 8) == 13 && png[12] == 'I' && png[13] == 'H' && png[14] == 'D' && png[15] == 'R'
               && Int32(png, 16) == width && Int32(png, 20) == height && png[24] == 8 && png[25] == 6
               && png[26] == 0 && png[27] == 0 && png[28] <= 1;
    }

    // tk2d frame UVs are fractions of the sheet, so a sheet scaled down in the native proportion still finds every
    // frame. Community sheets are often slightly smaller than the game's; a cropped or reshaped sheet is not.
    public static bool Fits(byte[] png, int nativeWidth, int nativeHeight)
    {
        if (png == null || png.Length < 33) return false;
        int width = Int32(png, 16), height = Int32(png, 20);
        return (long)width * nativeHeight == (long)height * nativeWidth
               && width <= nativeWidth && width * 2 >= nativeWidth
               && Matches(png, width, height);
    }

    private static int Int32(byte[] bytes, int at) =>
        (bytes[at] << 24) | (bytes[at + 1] << 16) | (bytes[at + 2] << 8) | bytes[at + 3];
}
