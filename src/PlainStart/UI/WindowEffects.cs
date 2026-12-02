using PlainStart.Interop;

namespace PlainStart.UI;

/// <summary>Dark acrylic backdrop, rounded corners, and hiding from the taskbar/Alt+Tab.</summary>
internal static class WindowEffects
{
    /// <summary>Returns false if the backdrop could not be applied (caller then paints a solid background).</summary>
    public static bool ApplyBackdrop(IntPtr hwnd)
    {
        var dark = 1;
        var round = Native.DWMWCP_ROUND;
        var backdrop = Native.DWMSBT_TRANSIENTWINDOW;
        var margins = new Native.MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };

        Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
        Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        var extended = Native.DwmExtendFrameIntoClientArea(hwnd, ref margins) == 0;
        var hr = Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
        return extended && hr == 0;
    }

    /// <summary>Lets the whole window (backdrop included) fade, via a layered-window alpha.</summary>
    public static void MakeLayered(IntPtr hwnd)
    {
        var ex = (long)Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE);
        Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE, new IntPtr(ex | Native.WS_EX_LAYERED));
        Native.SetLayeredWindowAttributes(hwnd, 0, 255, Native.LWA_ALPHA);
    }

    public static void MakeToolWindow(IntPtr hwnd)
    {
        var ex = (long)Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE);
        ex = (ex | Native.WS_EX_TOOLWINDOW) & ~Native.WS_EX_APPWINDOW;
        Native.SetWindowLongPtr(hwnd, Native.GWL_EXSTYLE, new IntPtr(ex));
    }
}
