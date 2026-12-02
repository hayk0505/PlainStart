using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PlainStart.Core.Catalog;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Storage;
using PlainStart.Interop;

namespace PlainStart.Shell;

/// <summary>Loads app icons through the shell (same icons Windows' Start shows), cached in memory.</summary>
public sealed class IconLoader
{
    readonly StaWorker _sta;
    // Pinned folders/files load on their own thread: a slow or unreachable drive must never hold
    // up the app list's icons (or the catalog, which shares the main shell worker).
    readonly StaWorker _pathSta = new("PlainStart path icons");
    readonly ConcurrentDictionary<string, Task<ImageSource?>> _cache = new(StringComparer.OrdinalIgnoreCase);

    public IconLoader(StaWorker sta) => _sta = sta;

    /// <summary>"Refresh icons": drops every loaded icon so the next request loads it again.</summary>
    public void Clear() => _cache.Clear();

    public Task<ImageSource?> GetAsync(AppEntry app, int sizePx) =>
        _cache.GetOrAdd($"{app.Key}|{sizePx}", _ => app.Kind is AppEntryKind.Folder or AppEntryKind.File
            ? _pathSta.Run(() => LoadPathIcon(app, sizePx))
            : _sta.Run(() => Load(app, sizePx)));

    /// <summary>
    /// Network paths get the standard folder/file icon without touching the network; local ones
    /// their real icon, or the standard one if that fails.
    /// </summary>
    static ImageSource? LoadPathIcon(AppEntry app, int sizePx)
    {
        var path = app.ShortcutPath ?? EnvPath.Expand(app.Key);
        if (!IsNetworkPath(path))
        {
            try
            {
                if (LoadFrom(path, sizePx) is { } image)
                    return image;
            }
            catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException or FileNotFoundException)
            {
                Log.Write(ex, $"Icon for {path}");
            }
        }
        return GenericIcon(path, app.Kind == AppEntryKind.Folder);
    }

    static bool IsNetworkPath(string path)
    {
        if (path.StartsWith(@"\\", StringComparison.Ordinal))
            return true;
        var root = Path.GetPathRoot(path);
        return !string.IsNullOrEmpty(root) && GetDriveTypeW(root) == 4 /* DRIVE_REMOTE */;
    }

    /// <summary>The shell's generic icon for a folder or for this file type; no disk or network access.</summary>
    static ImageSource? GenericIcon(string path, bool folder)
    {
        var info = new SHFILEINFOW();
        var attributes = folder ? 0x10u /* FILE_ATTRIBUTE_DIRECTORY */ : 0x80u /* FILE_ATTRIBUTE_NORMAL */;
        const uint SHGFI_ICON = 0x100, SHGFI_LARGEICON = 0x0, SHGFI_USEFILEATTRIBUTES = 0x10;
        if (SHGetFileInfoW(path, attributes, ref info, (uint)Marshal.SizeOf<SHFILEINFOW>(), SHGFI_ICON | SHGFI_LARGEICON | SHGFI_USEFILEATTRIBUTES) == IntPtr.Zero
            || info.hIcon == IntPtr.Zero)
            return null;
        try
        {
            var source = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(info.hIcon, System.Windows.Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return source;
        }
        finally
        {
            DestroyIcon(info.hIcon);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct SHFILEINFOW
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfoW(string path, uint attributes, ref SHFILEINFOW info, uint size, uint flags);

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern uint GetDriveTypeW(string root);

    static ImageSource? Load(AppEntry app, int sizePx)
    {
        if (app.Key.StartsWith("builtin:", StringComparison.OrdinalIgnoreCase))
            return null;

        // Prefer the AppsFolder item (same icon as Windows' Start); fall back to the shortcut file.
        var candidates = new List<string>();
        if (!EnvPath.IsPathKey(app.Key))
            candidates.Add(@"shell:AppsFolder\" + app.Key);
        if (app.ShortcutPath is not null)
            candidates.Add(app.ShortcutPath);
        else if (EnvPath.IsPathKey(app.Key))
            candidates.Add(EnvPath.Expand(app.Key));
        // Known-folder items with nested paths ({id}/dir/app.exe) cannot be parsed under shell:AppsFolder.
        if (ShellApi.ResolveKnownFolderPath(app.Key) is { } file)
            candidates.Add(file);

        Exception? last = null;
        foreach (var parsingName in candidates)
        {
            try
            {
                if (LoadFrom(parsingName, sizePx) is { } image)
                    return image;
            }
            catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException or FileNotFoundException)
            {
                last = ex;
            }
        }
        if (last is not null)
            Log.Write(last, $"Icon for {app.Key}");
        return null;
    }

    static ImageSource? LoadFrom(string parsingName, int sizePx) =>
        LoadRaw(parsingName, RequestSize(sizePx)) is { } raw ? ToBitmapSource(raw) : null;

    /// <summary>
    /// Ask the shell for twice the display size: its own scaling of small icons is rough, while
    /// WPF's high-quality downscale of a larger icon is smooth.
    /// </summary>
    internal static int RequestSize(int displayPx) => Math.Max(displayPx * 2, 48);

    internal readonly record struct RawIcon(int Width, int Height, byte[] Bgra, bool WasPremultiplied);

    internal static RawIcon? LoadRaw(string parsingName, int sizePx)
    {
        IShellItem? item = null;
        var hbitmap = IntPtr.Zero;
        try
        {
            var iid = ShellApi.IID_IShellItem;
            ShellApi.SHCreateItemFromParsingName(parsingName, IntPtr.Zero, ref iid, out item);
            var factory = (IShellItemImageFactory)item;
            var hr = factory.GetImage(new NativeSize { Cx = sizePx, Cy = sizePx }, SIIGBF.IconOnly | SIIGBF.BiggerSizeOk, out hbitmap);
            return hr == 0 && hbitmap != IntPtr.Zero ? ReadPixels(hbitmap) : null;
        }
        finally
        {
            if (hbitmap != IntPtr.Zero)
                Native.DeleteObject(hbitmap);
            if (item is not null)
                Marshal.ReleaseComObject(item);
        }
    }

    /// <summary>Premultiplies straight-alpha icons, then wraps the pixels for WPF.</summary>
    static BitmapSource ToBitmapSource(RawIcon raw)
    {
        if (!raw.WasPremultiplied)
            IconPixels.Premultiply(raw.Bgra);
        var source = BitmapSource.Create(raw.Width, raw.Height, 96, 96, PixelFormats.Pbgra32, null, raw.Bgra, raw.Width * 4);
        source.Freeze();
        return source;
    }

    /// <summary>
    /// Copies the 32-bit bitmap top-down via GetDIBits. Imaging.CreateBitmapSourceFromHBitmap
    /// would drop the alpha channel.
    /// </summary>
    static RawIcon? ReadPixels(IntPtr hbitmap)
    {
        if (Native.GetObject(hbitmap, Marshal.SizeOf<Native.BITMAP>(), out var bm) == 0 || bm.bmWidth <= 0 || bm.bmHeight <= 0)
            return null;

        var width = bm.bmWidth;
        var height = Math.Abs(bm.bmHeight);
        var stride = width * 4;
        var pixels = new byte[stride * height];
        var header = new Native.BITMAPINFOHEADER
        {
            biSize = Marshal.SizeOf<Native.BITMAPINFOHEADER>(),
            biWidth = width,
            biHeight = -height, // negative = top-down rows
            biPlanes = 1,
            biBitCount = 32,
            biCompression = 0, // BI_RGB
        };

        var hdc = Native.CreateCompatibleDC(IntPtr.Zero);
        try
        {
            if (Native.GetDIBits(hdc, hbitmap, 0, (uint)height, pixels, ref header, 0 /* DIB_RGB_COLORS */) == 0)
                return null;
        }
        finally
        {
            Native.DeleteDC(hdc);
        }

        return new RawIcon(width, height, pixels, IconPixels.IsPremultiplied(pixels));
    }
}
