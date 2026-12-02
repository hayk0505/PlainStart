namespace PlainStart.Core.Storage;

/// <summary>Turns a photo's EXIF Orientation tag (274) into the clockwise rotation that shows it upright.</summary>
public static class ExifOrientation
{
    /// <summary>3 → 180, 6 → 90, 8 → 270; anything else (including the rare mirrored values) → 0.</summary>
    public static int Degrees(int orientation) => orientation switch
    {
        3 => 180,
        6 => 90,
        8 => 270,
        _ => 0,
    };
}
