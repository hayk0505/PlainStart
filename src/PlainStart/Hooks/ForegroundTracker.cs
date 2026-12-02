using System.Runtime.InteropServices;
using System.Text;
using PlainStart.Core.Diagnostics;

namespace PlainStart.Hooks;

/// <summary>
/// Watches which app is in front (out-of-context WinEvent: nothing is loaded into other processes)
/// and reports whether PlainStart should stand aside, e.g. for Moonlight or Remote Desktop.
/// </summary>
internal sealed class ForegroundTracker
{
    const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
    const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    readonly Func<IReadOnlyList<string>> _standAsideList;
    readonly Action<bool> _onStandAsideChanged;
    readonly WinEventProc _proc;
    IntPtr _hook;
    bool _standingAside;

    public ForegroundTracker(Func<IReadOnlyList<string>> standAsideList, Action<bool> onStandAsideChanged)
    {
        _standAsideList = standAsideList;
        _onStandAsideChanged = onStandAsideChanged;
        _proc = OnForegroundChanged;
    }

    /// <summary>Must be called on a thread that runs a message loop (the hook thread).</summary>
    public void Install()
    {
        _hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _proc, 0, 0,
            WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
        if (_hook == IntPtr.Zero)
            Log.Write("Foreground tracking unavailable");
        OnForegroundChanged(IntPtr.Zero, EVENT_SYSTEM_FOREGROUND, GetForegroundWindow(), 0, 0, 0, 0);
    }

    public void Uninstall()
    {
        if (_hook != IntPtr.Zero)
            UnhookWinEvent(_hook);
        _hook = IntPtr.Zero;
    }

    void OnForegroundChanged(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        var name = ProcessFileName(hwnd);
        var standAside = name is not null && _standAsideList().Contains(name, StringComparer.OrdinalIgnoreCase);
        if (standAside == _standingAside)
            return;
        _standingAside = standAside;
        Log.Write(standAside ? $"Standing aside for {name}" : "No longer standing aside");
        _onStandAsideChanged(standAside);
    }

    static string? ProcessFileName(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
            return null;
        GetWindowThreadProcessId(hwnd, out var pid);
        var process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (process == IntPtr.Zero)
            return null; // e.g. an elevated app; our hooks do not see its input anyway
        try
        {
            var sb = new StringBuilder(1024);
            var size = sb.Capacity;
            return QueryFullProcessImageNameW(process, 0, sb, ref size) ? Path.GetFileName(sb.ToString()) : null;
        }
        finally
        {
            CloseHandle(process);
        }
    }

    delegate void WinEventProc(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint idEventThread, uint dwmsEventTime);

    [DllImport("user32.dll")]
    static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventProc lpfnWinEventProc,
        uint idProcess, uint idThread, uint dwFlags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint pid);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool QueryFullProcessImageNameW(IntPtr hProcess, uint flags, StringBuilder exeName, ref int size);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool CloseHandle(IntPtr handle);
}
