namespace PlainStart.Core.Input;

[Flags]
public enum Modifiers { None = 0, Ctrl = 1, Shift = 2, Alt = 4 }

/// <param name="VkCode">Virtual key code (left/right specific, as low-level hooks report it).</param>
/// <param name="IsDown">Key-down (true) or key-up (false).</param>
/// <param name="IsRepeat">For Win-downs: the key was already down before this event (auto-repeat).</param>
/// <param name="IsOurs">Injected by PlainStart itself (carries <see cref="WinKeyStateMachine.OurMarker"/>).</param>
/// <param name="Mods">Ctrl/Shift/Alt state at the time of the event.</param>
public readonly record struct KeyInput(int VkCode, bool IsDown, bool IsRepeat, bool IsOurs, Modifiers Mods);

/// <param name="Swallow">Do not pass the event on to Windows.</param>
/// <param name="Toggle">Show or hide the PlainStart menu.</param>
/// <param name="ReleaseWinVk">When not 0: inject mask-key down/up, then key-up of this Win key, all marked as ours.</param>
public readonly record struct KeyDecision(bool Swallow, bool Toggle, int ReleaseWinVk)
{
    public static readonly KeyDecision Pass = new(false, false, 0);
}

/// <summary>A rectangle in physical screen pixels; Right and Bottom are exclusive.</summary>
public readonly record struct ScreenRect(int Left, int Top, int Right, int Bottom)
{
    public bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;
}

public readonly record struct MouseDecision(bool Swallow, bool Toggle, ScreenRect? Button)
{
    public static readonly MouseDecision Pass = new(false, false, null);
}

public enum ToggleSource { WinKey, CtrlEsc, StartButton, Command, Tray }

public readonly record struct ToggleRequest(ToggleSource Source, ScreenRect? Button);
