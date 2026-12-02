using System.Runtime.InteropServices;
using PlainStart.Core.Diagnostics;

namespace PlainStart.Hooks;

/// <summary>
/// A message-loop thread for out-of-context WinEvent hooks (foreground changes, windows appearing),
/// kept separate from the keyboard/mouse hook thread so those callbacks are never delayed.
/// </summary>
internal sealed class WinEventThread : IDisposable
{
    const uint WM_QUIT = 0x0012;

    readonly Action _install;
    readonly Action _uninstall;
    readonly ManualResetEventSlim _ready = new();
    Thread? _thread;
    uint _threadId;

    public WinEventThread(Action install, Action uninstall)
    {
        _install = install;
        _uninstall = uninstall;
    }

    public void Start()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "PlainStart window events" };
        _thread.Start();
        _ready.Wait(TimeSpan.FromSeconds(5));
    }

    void Run()
    {
        _threadId = GetCurrentThreadId();
        PeekMessageW(out _, IntPtr.Zero, 0, 0, 0);
        try { _install(); }
        catch (Exception ex) { Log.Write(ex, "Installing window-event hooks"); }
        _ready.Set();
        while (GetMessageW(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessageW(ref msg);
        }
        _uninstall();
    }

    public void Dispose()
    {
        if (_threadId != 0)
            PostThreadMessageW(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        _thread?.Join(TimeSpan.FromSeconds(2));
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int x;
        public int y;
    }

    [DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    static extern int GetMessageW(out MSG lpMsg, IntPtr hWnd, uint min, uint max);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool PeekMessageW(out MSG lpMsg, IntPtr hWnd, uint min, uint max, uint remove);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    static extern IntPtr DispatchMessageW(ref MSG lpMsg);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool PostThreadMessageW(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);
}
