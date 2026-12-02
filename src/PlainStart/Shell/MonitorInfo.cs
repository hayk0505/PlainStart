using System.Runtime.InteropServices;
using PlainStart.Core.Input;
using PlainStart.Core.Placement;
using PlainStart.Interop;

namespace PlainStart.Shell;

/// <summary>
/// Where the menu may open on a monitor: the area free of the taskbar (in physical pixels), the
/// screen edge the taskbar is on, and the monitor's scale.
/// </summary>
internal readonly record struct MonitorArea(RectD FreeAreaPx, TaskbarEdge Edge, double Scale)
{
    public RectD FreeAreaDips => new(FreeAreaPx.X / Scale, FreeAreaPx.Y / Scale, FreeAreaPx.Width / Scale, FreeAreaPx.Height / Scale);
}

internal static class MonitorInfo
{
    static readonly string[] TaskbarClasses = ["Shell_TrayWnd", "Shell_SecondaryTrayWnd"];

    /// <summary>
    /// Start button click → that button's monitor; Win key / Ctrl+Esc → the foreground window's
    /// monitor; anything else → the primary monitor. The taskbar's edge there comes from where its
    /// Start button is on screen (<paramref name="startButtons"/>), then the taskbar window, then the
    /// work area (see <see cref="TaskbarEdges.Detect"/>).
    /// </summary>
    public static MonitorArea For(ToggleRequest request, IntPtr ownWindow, IReadOnlyList<ScreenRect> startButtons)
    {
        IntPtr monitor;
        if (request.Button is { } b)
        {
            monitor = Native.MonitorFromPoint(Center(b), Native.MONITOR_DEFAULTTONEAREST);
        }
        else if (request.Source is ToggleSource.WinKey or ToggleSource.CtrlEsc
                 && Native.GetForegroundWindow() is var fg && fg != IntPtr.Zero && fg != ownWindow)
        {
            monitor = Native.MonitorFromWindow(fg, Native.MONITOR_DEFAULTTOPRIMARY);
        }
        else
        {
            monitor = Native.MonitorFromPoint(new Native.POINT(), Native.MONITOR_DEFAULTTOPRIMARY);
        }

        var info = new Native.MONITORINFO { cbSize = Marshal.SizeOf<Native.MONITORINFO>() };
        Native.GetMonitorInfoW(monitor, ref info);
        var scale = Native.GetDpiForMonitor(monitor, 0 /* MDT_EFFECTIVE_DPI */, out var dpiX, out _) == 0 && dpiX > 0 ? dpiX / 96.0 : 1.0;

        // The clicked button, or the one on this monitor.
        ScreenRect? button = request.Button;
        button ??= startButtons.Cast<ScreenRect?>().FirstOrDefault(r => Native.MonitorFromPoint(Center(r!.Value), Native.MONITOR_DEFAULTTONEAREST) == monitor);
        var monitorRect = Rect(info.rcMonitor);
        var work = Rect(info.rcWork);
        var buttonRect = button is { } s ? new RectD(s.Left, s.Top, s.Right - s.Left, s.Bottom - s.Top) : (RectD?)null;
        var edge = TaskbarEdges.Detect(monitorRect, work, buttonRect, TaskbarWindowOn(monitor));
        return new MonitorArea(TaskbarEdges.FreeArea(work, edge, buttonRect), edge, scale);
    }

    /// <summary>The main or a secondary taskbar window on this monitor, if there is one.</summary>
    static RectD? TaskbarWindowOn(IntPtr monitor)
    {
        foreach (var cls in TaskbarClasses)
        {
            for (var h = Native.FindWindowExW(IntPtr.Zero, IntPtr.Zero, cls, null); h != IntPtr.Zero; h = Native.FindWindowExW(IntPtr.Zero, h, cls, null))
            {
                if (Native.MonitorFromWindow(h, Native.MONITOR_DEFAULTTONEAREST) == monitor && Native.GetWindowRectOf(h, out var r))
                    return Rect(r);
            }
        }
        return null;
    }

    static RectD Rect(Native.RECT r) => new(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);

    static Native.POINT Center(ScreenRect r) => new() { X = (r.Left + r.Right) / 2, Y = (r.Top + r.Bottom) / 2 };
}
