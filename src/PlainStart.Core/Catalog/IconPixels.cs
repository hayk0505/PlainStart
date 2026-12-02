namespace PlainStart.Core.Catalog;

/// <summary>
/// Shell icon bitmaps are 32-bit BGRA, but whether the colours are already multiplied by alpha
/// varies by icon. Showing straight-alpha pixels as premultiplied gives bright jagged fringes;
/// the reverse gives dark halos. These helpers detect the format and convert to premultiplied.
/// </summary>
public static class IconPixels
{
    /// <summary>False if any pixel has a colour channel brighter than its alpha (impossible when premultiplied).</summary>
    public static bool IsPremultiplied(ReadOnlySpan<byte> bgra)
    {
        for (var i = 0; i + 3 < bgra.Length; i += 4)
        {
            var a = bgra[i + 3];
            if (a == 255)
                continue;
            if (bgra[i] > a || bgra[i + 1] > a || bgra[i + 2] > a)
                return false;
        }
        return true;
    }

    /// <summary>Converts straight-alpha BGRA to premultiplied, in place.</summary>
    public static void Premultiply(Span<byte> bgra)
    {
        for (var i = 0; i + 3 < bgra.Length; i += 4)
        {
            var a = bgra[i + 3];
            if (a == 255)
                continue;
            bgra[i] = (byte)((bgra[i] * a + 127) / 255);
            bgra[i + 1] = (byte)((bgra[i + 1] * a + 127) / 255);
            bgra[i + 2] = (byte)((bgra[i + 2] * a + 127) / 255);
        }
    }
}
