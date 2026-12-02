using System.Runtime.InteropServices;
using PlainStart.Interop;

namespace PlainStart.UI;

/// <summary>
/// Windows only lets a process take the foreground under certain conditions. PlainStart injects a
/// marked mask key right before opening (which makes it the last input source); if Windows still
/// refuses, it briefly attaches to the foreground thread's input queue.
/// </summary>
internal static class FocusHelper
{
    public static void ForceForeground(IntPtr hwnd)
    {
        if (Native.GetForegroundWindow() == hwnd)
            return;
        Native.SetForegroundWindow(hwnd);
        var fg = Native.GetForegroundWindow();
        if (fg == hwnd || fg == IntPtr.Zero || IsHungAppWindow(fg))
            return;

        var fgThread = GetWindowThreadProcessId(fg, out _);
        var ourThread = GetCurrentThreadId();
        if (fgThread == ourThread)
            return;
        if (AttachThreadInput(ourThread, fgThread, true))
        {
            try
            {
                Native.SetForegroundWindow(hwnd);
                SetFocus(hwnd);
            }
            finally
            {
                AttachThreadInput(ourThread, fgThread, false);
            }
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool IsHungAppWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, [MarshalAs(UnmanagedType.Bool)] bool fAttach);

    [DllImport("user32.dll")]
    static extern IntPtr SetFocus(IntPtr hWnd);
}
