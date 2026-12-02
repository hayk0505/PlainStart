using System.Runtime.InteropServices;
using PlainStart.Core.Diagnostics;
using PlainStart.Core.Input;

namespace PlainStart.Hooks;

/// <summary>
/// Runs the low-level keyboard and mouse hooks on a dedicated thread. These hooks are called in
/// PlainStart's own process (no DLL is loaded into any other process). Callbacks only consult the
/// decision state machines and post messages; slow work (injecting keys, opening the menu) happens
/// in this thread's message loop right after the callback returns.
/// </summary>
internal sealed unsafe class HookThread : IDisposable
{
    const int WH_KEYBOARD_LL = 13;
    const int WH_MOUSE_LL = 14;
    const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
    const int WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202, WM_RBUTTONDOWN = 0x0204, WM_MBUTTONDOWN = 0x0207, WM_XBUTTONDOWN = 0x020B;
    const uint WM_QUIT = 0x0012;
    const uint WM_APP_TOGGLE = 0x8001;    // wParam: Win key to release (0 = none)
    const uint WM_APP_REINSTALL = 0x8002;
    const uint WM_APP_RELEASE = 0x8003;   // wParam: Win key to release, without opening the menu
    const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12;

    static readonly TimeSpan ReinstallInterval = TimeSpan.FromSeconds(15);

    readonly WinKeyStateMachine _keys;
    readonly StartButtonClickFilter _clicks;
    readonly Action<ToggleRequest> _onToggle;
    readonly HookProc _keyboardProc;
    readonly HookProc _mouseProc;
    readonly ManualResetEventSlim _ready = new();
    Thread? _thread;
    uint _threadId;
    IntPtr _keyboardHook;
    IntPtr _mouseHook;
    Timer? _timer;
    ToggleRequest _pendingToggle;

    public HookThread(WinKeyStateMachine keys, StartButtonClickFilter clicks, Action<ToggleRequest> onToggle)
    {
        _keys = keys;
        _clicks = clicks;
        _onToggle = onToggle;
        _keyboardProc = KeyboardProc;
        _mouseProc = MouseProc;
    }

    public void Start()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "PlainStart hooks" };
        _thread.Start();
        _ready.Wait(TimeSpan.FromSeconds(5));
        _timer = new Timer(_ => Reinstall(), null, ReinstallInterval, ReinstallInterval);
    }

    /// <summary>Installs fresh hooks, then removes the old ones (Windows may silently drop a slow hook).</summary>
    public void Reinstall()
    {
        if (_threadId != 0)
            PostThreadMessageW(_threadId, WM_APP_REINSTALL, IntPtr.Zero, IntPtr.Zero);
    }

    void Run()
    {
        _threadId = GetCurrentThreadId();
        PeekMessageW(out _, IntPtr.Zero, 0, 0, 0); // create this thread's message queue
        InstallHooks();
        _ready.Set();

        while (GetMessageW(out var msg, IntPtr.Zero, 0, 0) > 0)
        {
            switch (msg.message)
            {
                case WM_APP_TOGGLE:
                    var releaseVk = (int)msg.wParam;
                    if (releaseVk != 0)
                        KeyInjector.SendMaskThenKeyUp(releaseVk);
                    else
                        KeyInjector.SendMask();
                    try { _onToggle(_pendingToggle); }
                    catch (Exception ex) { Log.Write(ex, "Toggle"); }
                    break;
                case WM_APP_RELEASE:
                    KeyInjector.SendMaskThenKeyUp((int)msg.wParam);
                    break;
                case WM_APP_REINSTALL:
                    InstallHooks();
                    break;
                default:
                    TranslateMessage(ref msg);
                    DispatchMessageW(ref msg);
                    break;
            }
        }

        Unhook(ref _keyboardHook);
        Unhook(ref _mouseHook);
    }

    void InstallHooks()
    {
        var module = GetModuleHandleW(null);
        var wantKeyboard = _keys.Enabled;
        var wantMouse = _keys.Enabled || _clicks.Enabled;

        var newKeyboard = wantKeyboard ? SetWindowsHookExW(WH_KEYBOARD_LL, _keyboardProc, module, 0) : IntPtr.Zero;
        var newMouse = wantMouse ? SetWindowsHookExW(WH_MOUSE_LL, _mouseProc, module, 0) : IntPtr.Zero;
        if (wantKeyboard && newKeyboard == IntPtr.Zero)
            Log.Write($"Keyboard hook failed: Win32 error {Marshal.GetLastWin32Error()}");
        if (wantMouse && newMouse == IntPtr.Zero)
            Log.Write($"Mouse hook failed: Win32 error {Marshal.GetLastWin32Error()}");

        Unhook(ref _keyboardHook);
        Unhook(ref _mouseHook);
        _keyboardHook = newKeyboard;
        _mouseHook = newMouse;
    }

    static void Unhook(ref IntPtr hook)
    {
        if (hook != IntPtr.Zero)
            UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero;
    }

    IntPtr KeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var info = (KBDLLHOOKSTRUCT*)lParam;
            var message = (int)wParam;
            var down = message is WM_KEYDOWN or WM_SYSKEYDOWN;
            if (down || message is WM_KEYUP or WM_SYSKEYUP)
            {
                var vk = (int)info->vkCode;
                var isWin = vk is WinKeyStateMachine.VkLWin or WinKeyStateMachine.VkRWin;
                var input = new KeyInput(
                    vk,
                    down,
                    IsRepeat: down && isWin && IsDown(vk),
                    IsOurs: (nuint)info->dwExtraInfo == WinKeyStateMachine.OurMarker,
                    Mods: (IsDown(VK_CONTROL) ? Modifiers.Ctrl : 0) | (IsDown(VK_SHIFT) ? Modifiers.Shift : 0) | (IsDown(VK_MENU) ? Modifiers.Alt : 0));

                var decision = _keys.OnKey(input);
                if (decision.Toggle)
                {
                    _pendingToggle = new ToggleRequest(isWin ? ToggleSource.WinKey : ToggleSource.CtrlEsc, null);
                    PostThreadMessageW(_threadId, WM_APP_TOGGLE, decision.ReleaseWinVk, IntPtr.Zero);
                }
                else if (decision.ReleaseWinVk != 0)
                {
                    PostThreadMessageW(_threadId, WM_APP_RELEASE, decision.ReleaseWinVk, IntPtr.Zero);
                }
                if (decision.Swallow)
                    return 1;
            }
        }
        return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    IntPtr MouseProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            var info = (MSLLHOOKSTRUCT*)lParam;
            var message = (int)wParam;
            if (message is WM_LBUTTONDOWN or WM_RBUTTONDOWN or WM_MBUTTONDOWN or WM_XBUTTONDOWN)
                _keys.OnMouseButtonDown();

            if (message == WM_LBUTTONDOWN)
            {
                var decision = _clicks.OnLeftDown(info->pt.X, info->pt.Y);
                if (decision.Toggle)
                {
                    _pendingToggle = new ToggleRequest(ToggleSource.StartButton, decision.Button);
                    PostThreadMessageW(_threadId, WM_APP_TOGGLE, IntPtr.Zero, IntPtr.Zero);
                }
                if (decision.Swallow)
                    return 1;
            }
            else if (message == WM_LBUTTONUP && _clicks.OnLeftUp().Swallow)
            {
                return 1;
            }
        }
        return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    static bool IsDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    public void Dispose()
    {
        _timer?.Dispose();
        if (_threadId != 0)
            PostThreadMessageW(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        _thread?.Join(TimeSpan.FromSeconds(2));
    }

    // ---- interop ----

    delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    struct MSLLHOOKSTRUCT
    {
        public POINT pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr SetWindowsHookExW(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int vKey);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr GetModuleHandleW(string? lpModuleName);

    [DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    static extern int GetMessageW(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool PeekMessageW(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    static extern IntPtr DispatchMessageW(ref MSG lpMsg);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool PostThreadMessageW(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    static bool PostThreadMessageW(uint idThread, uint msg, int wParam, IntPtr lParam) =>
        PostThreadMessageW(idThread, msg, new IntPtr(wParam), lParam);
}
