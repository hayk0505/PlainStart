using System.Runtime.InteropServices;
using PlainStart.Core.Diagnostics;

namespace PlainStart.Hooks;

/// <summary>
/// On a centered taskbar the Start button shifts whenever a window gains or loses a taskbar
/// button. This watches windows being shown or hidden (out-of-context WinEvent; nothing is loaded
/// into other processes) and reports the ones that have a taskbar button.
/// </summary>
internal sealed class TaskbarChangeWatcher
{
    const uint EVENT_OBJECT_SHOW = 0x8002;
    const uint EVENT_OBJECT_HIDE = 0x8003;
    const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
    const int OBJID_WINDOW = 0;
    const uint GA_ROOT = 2;
    const uint GW_OWNER = 4;
    const int GWL_EXSTYLE = -20;
    const long WS_EX_TOOLWINDOW = 0x00000080;
    const long WS_EX_APPWINDOW = 0x00040000;

    readonly Func<bool> _isCentered;
    readonly Action _onChange;
    readonly WinEventProc _proc;
    IntPtr _hook;

    public TaskbarChangeWatcher(Func<bool> isCentered, Action onChange)
    {
        _isCentered = isCentered;
        _onChange = onChange;
        _proc = OnEvent;
    }

    /// <summary>Must be called on a thread that runs a message loop.</summary>
    public void Install()
    {
        _hook = SetWinEventHook(EVENT_OBJECT_SHOW, EVENT_OBJECT_HIDE, IntPtr.Zero, _proc, 0, 0,
            WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        if (_hook == IntPtr.Zero)
            Log.Write("Taskbar change watching unavailable");
    }

    public void Uninstall()
    {
        if (_hook != IntPtr.Zero)
            UnhookWinEvent(_hook);
        _hook = IntPtr.Zero;
    }

    void OnEvent(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (idObject != OBJID_WINDOW || idChild != 0 || hwnd == IntPtr.Zero || !_isCentered())
            return;
        if (GetAncestor(hwnd, GA_ROOT) != hwnd || !HasTaskbarButton(hwnd))
            return;
        _onChange();
    }

    /// <summary>The usual rule: app windows, or unowned windows that are not tool windows.</summary>
    static bool HasTaskbarButton(IntPtr hwnd)
    {
        var ex = (long)GetWindowLongPtrW(hwnd, GWL_EXSTYLE);
        if ((ex & WS_EX_APPWINDOW) != 0)
            return true;
        if ((ex & WS_EX_TOOLWINDOW) != 0)
            return false;
        return GetWindow(hwnd, GW_OWNER) == IntPtr.Zero;
    }

    delegate void WinEventProc(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint idEventThread, uint dwmsEventTime);

    [DllImport("user32.dll")]
    static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmod, WinEventProc proc, uint idProcess, uint idThread, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool UnhookWinEvent(IntPtr hook);

    [DllImport("user32.dll")]
    static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);

    [DllImport("user32.dll")]
    static extern IntPtr GetWindowLongPtrW(IntPtr hwnd, int index);
}
