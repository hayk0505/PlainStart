using PlainStart.Core.Input;

namespace PlainStart.Tests.Input;

public class WinKeyStateMachineTests
{
    const int LWin = WinKeyStateMachine.VkLWin, RWin = WinKeyStateMachine.VkRWin, Esc = WinKeyStateMachine.VkEscape;

    static KeyInput Down(int vk, bool repeat = false, bool ours = false, Modifiers mods = Modifiers.None) => new(vk, true, repeat, ours, mods);
    static KeyInput Up(int vk, bool ours = false, Modifiers mods = Modifiers.None) => new(vk, false, false, ours, mods);

    [Fact]
    public void Win_tap_toggles_and_masks()
    {
        var m = new WinKeyStateMachine();
        Assert.Equal(KeyDecision.Pass, m.OnKey(Down(LWin)));
        Assert.Equal(new KeyDecision(true, true, LWin), m.OnKey(Up(LWin)));
    }

    [Fact]
    public void RWin_tap_releases_rwin()
    {
        var m = new WinKeyStateMachine();
        m.OnKey(Down(RWin));
        Assert.Equal(new KeyDecision(true, true, RWin), m.OnKey(Up(RWin)));
    }

    [Fact]
    public void Win_combo_passes_everything()
    {
        var m = new WinKeyStateMachine();
        m.OnKey(Down(LWin));
        Assert.Equal(KeyDecision.Pass, m.OnKey(Down(0x45)));
        m.OnKey(Up(0x45));
        Assert.Equal(KeyDecision.Pass, m.OnKey(Up(LWin)));
    }

    [Fact]
    public void Autorepeat_does_not_break_tap()
    {
        var m = new WinKeyStateMachine();
        m.OnKey(Down(LWin));
        m.OnKey(Down(LWin, repeat: true));
        m.OnKey(Down(LWin, repeat: true));
        Assert.True(m.OnKey(Up(LWin)).Toggle);
    }

    [Fact]
    public void Mouse_click_then_autorepeat_still_counts_as_combo()
    {
        var m = new WinKeyStateMachine();
        m.OnKey(Down(LWin));
        m.OnMouseButtonDown();
        m.OnKey(Down(LWin, repeat: true));
        Assert.False(m.OnKey(Up(LWin)).Toggle);
    }

    [Fact]
    public void Win_click_masks_so_neither_menu_opens()
    {
        // Windows itself would open its Start menu after Win+click; PlainStart opens nothing.
        var m = new WinKeyStateMachine();
        m.OnKey(Down(LWin));
        m.OnMouseButtonDown();
        Assert.Equal(new KeyDecision(true, false, LWin), m.OnKey(Up(LWin)));
    }

    [Fact]
    public void Win_click_plus_key_combo_passes()
    {
        var m = new WinKeyStateMachine();
        m.OnKey(Down(LWin));
        m.OnMouseButtonDown();
        m.OnKey(Down(0x45));
        Assert.Equal(KeyDecision.Pass, m.OnKey(Up(LWin)));
    }

    [Fact]
    public void Our_injected_keys_are_ignored()
    {
        var m = new WinKeyStateMachine();
        m.OnKey(Down(LWin));
        Assert.Equal(KeyDecision.Pass, m.OnKey(Down(WinKeyStateMachine.VkMask, ours: true)));
        m.OnKey(Up(WinKeyStateMachine.VkMask, ours: true));
        Assert.True(m.OnKey(Up(LWin)).Toggle);
        Assert.Equal(KeyDecision.Pass, m.OnKey(Up(LWin, ours: true)));
    }

    [Fact]
    public void Foreign_injected_keys_count_as_combo()
    {
        var m = new WinKeyStateMachine();
        m.OnKey(Down(LWin));
        m.OnKey(Down(0x44));
        Assert.False(m.OnKey(Up(LWin)).Toggle);
    }

    [Fact]
    public void Stand_aside_at_press_time_passes()
    {
        var m = new WinKeyStateMachine { StandAside = true };
        m.OnKey(Down(LWin));
        m.StandAside = false;
        Assert.Equal(KeyDecision.Pass, m.OnKey(Up(LWin)));
    }

    [Fact]
    public void Disabled_passes()
    {
        var m = new WinKeyStateMachine { Enabled = false };
        m.OnKey(Down(LWin));
        Assert.Equal(KeyDecision.Pass, m.OnKey(Up(LWin)));
    }

    [Fact]
    public void Win_up_without_down_passes() => Assert.Equal(KeyDecision.Pass, new WinKeyStateMachine().OnKey(Up(LWin)));

    [Fact]
    public void Fresh_down_resets_stale_state()
    {
        var m = new WinKeyStateMachine();
        m.OnKey(Down(LWin));
        m.OnKey(Down(0x45));
        // The Win-up was never seen (e.g. released while an elevated window had focus).
        m.OnKey(Down(LWin));
        Assert.True(m.OnKey(Up(LWin)).Toggle);
    }

    [Fact]
    public void Ctrl_esc_toggles_and_swallows_pair()
    {
        var m = new WinKeyStateMachine();
        Assert.Equal(new KeyDecision(true, true, 0), m.OnKey(Down(Esc, mods: Modifiers.Ctrl)));
        Assert.Equal(new KeyDecision(true, false, 0), m.OnKey(Up(Esc, mods: Modifiers.Ctrl)));
    }

    [Fact]
    public void Ctrl_shift_esc_passes() =>
        Assert.Equal(KeyDecision.Pass, new WinKeyStateMachine().OnKey(Down(Esc, mods: Modifiers.Ctrl | Modifiers.Shift)));

    [Fact]
    public void Ctrl_alt_esc_passes() =>
        Assert.Equal(KeyDecision.Pass, new WinKeyStateMachine().OnKey(Down(Esc, mods: Modifiers.Ctrl | Modifiers.Alt)));

    [Fact]
    public void Plain_esc_passes() => Assert.Equal(KeyDecision.Pass, new WinKeyStateMachine().OnKey(Down(Esc)));

    [Fact]
    public void Ctrl_esc_while_standing_aside_passes() =>
        Assert.Equal(KeyDecision.Pass, new WinKeyStateMachine { StandAside = true }.OnKey(Down(Esc, mods: Modifiers.Ctrl)));

    [Fact]
    public void Esc_up_after_passed_esc_down_passes()
    {
        var m = new WinKeyStateMachine();
        m.OnKey(Down(Esc));
        Assert.Equal(KeyDecision.Pass, m.OnKey(Up(Esc, mods: Modifiers.Ctrl)));
    }
}
