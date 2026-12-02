using System.Runtime.InteropServices;
using PlainStart.Core.Input;

namespace PlainStart.Hooks;

/// <summary>
/// Sends the few synthetic key presses PlainStart needs. Every event carries
/// <see cref="WinKeyStateMachine.OurMarker"/> so PlainStart's own hook ignores it.
/// </summary>
internal static class KeyInjector
{
    const uint INPUT_KEYBOARD = 1;
    const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    const uint KEYEVENTF_KEYUP = 0x0002;

    /// <summary>Mask key down/up, then the Win key up: Windows sees a "combo" and does not open its Start menu.</summary>
    public static void SendMaskThenKeyUp(int winVk) => Send(
        Key(WinKeyStateMachine.VkMask, up: false),
        Key(WinKeyStateMachine.VkMask, up: true),
        Key(winVk, up: true, extended: true));

    /// <summary>Mask key down/up only; makes PlainStart the last input source so it may take focus.</summary>
    public static void SendMask() => Send(
        Key(WinKeyStateMachine.VkMask, up: false),
        Key(WinKeyStateMachine.VkMask, up: true));

    /// <summary>A Win key tap that PlainStart's hook lets through, so Windows opens its own Start menu.</summary>
    public static void SendWinTap() => Send(
        Key(WinKeyStateMachine.VkLWin, up: false, extended: true),
        Key(WinKeyStateMachine.VkLWin, up: true, extended: true));

    static INPUT Key(int vk, bool up, bool extended = false) => new()
    {
        type = INPUT_KEYBOARD,
        u = new InputUnion
        {
            ki = new KEYBDINPUT
            {
                wVk = (ushort)vk,
                dwFlags = (up ? KEYEVENTF_KEYUP : 0) | (extended ? KEYEVENTF_EXTENDEDKEY : 0),
                dwExtraInfo = (IntPtr)(long)WinKeyStateMachine.OurMarker,
            },
        },
    };

    static void Send(params INPUT[] inputs) => SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());

    [StructLayout(LayoutKind.Sequential)]
    struct INPUT
    {
        public uint type;
        public InputUnion u;
    }

    [StructLayout(LayoutKind.Explicit)]
    struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
}
