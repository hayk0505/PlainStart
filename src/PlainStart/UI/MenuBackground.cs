using System.Windows.Media;
using System.Windows.Media.Imaging;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Storage;

namespace PlainStart.UI;

/// <summary>
/// Decodes the background picture once: upright (EXIF rotation), no wider than the widest screen,
/// and without keeping the file open.
/// </summary>
static class MenuBackground
{
    /// <summary>The picture, or null (logged) when the file is missing or Windows can't read it.</summary>
    internal static ImageSource? Load(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                Log.Write($"Background image missing: {path}");
                return null;
            }

            // A stream rather than a URI: file paths containing '#' or '%' break URIs.
            using var stream = File.OpenRead(path);
            // Colour profiles are ignored: WPF rejects some valid photos' embedded profiles, and the
            // difference wouldn't show under the menu's dark tint.
            var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile,
                BitmapCacheOption.None).Frames[0];
            var pixelWidth = frame.PixelWidth;
            var degrees = ExifOrientation.Degrees(ReadOrientation(frame));

            stream.Position = 0;
            var widest = System.Windows.Forms.Screen.AllScreens.Max(s => s.Bounds.Width);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.StreamSource = stream;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            // No IgnoreImageCache: WPF's image cache is keyed by URI, and with a stream source that
            // option throws ArgumentNullException ('key'). Streams are never cached anyway.
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            if (widest > 0 && pixelWidth > widest)
                bitmap.DecodePixelWidth = widest;
            bitmap.EndInit();
            bitmap.Freeze();
            if (degrees == 0)
                return bitmap;

            var upright = new TransformedBitmap(bitmap, new RotateTransform(degrees));
            upright.Freeze();
            return upright;
        }
        catch (Exception ex)
        {
            // Any failure means "can't use this picture": this runs at startup, and a decoder error of an
            // unexpected type (WIC maps HRESULTs to Overflow/NotImplemented/... exceptions) must never
            // stop PlainStart from finishing its start-up.
            Log.Write(ex, "Loading background image");
            return null;
        }
    }

    /// <summary>The EXIF Orientation tag, or 0 when the format has none.</summary>
    static int ReadOrientation(BitmapFrame frame)
    {
        try
        {
            return frame.Metadata is BitmapMetadata meta && meta.GetQuery("/app1/ifd/{ushort=274}") is { } value
                ? Convert.ToInt32(value)
                : 0;
        }
        catch (Exception)
        {
            return 0; // no readable orientation: show the picture as stored
        }
    }
}
