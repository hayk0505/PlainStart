namespace PlainStart.Core.Input;

/// <summary>
/// Decides, for every key event seen by the low-level keyboard hook, whether a lone Win press
/// should open PlainStart instead of the Windows Start menu. Win shortcuts (Win+E, Win+R, ...)
/// pass through untouched. Runs on the hook thread only; <see cref="Enabled"/> and
/// <see cref="StandAside"/> may be written from other threads.
/// </summary>
public sealed class WinKeyStateMachine
{
    public const int VkLWin = 0x5B;
    public const int VkRWin = 0x5C;
    public const int VkEscape = 0x1B;
    /// <summary>Unassigned virtual key used to make Windows treat a Win tap as a combo.</summary>
    public const int VkMask = 0xE8;
    /// <summary>dwExtraInfo on every input PlainStart injects ("PLST").</summary>
    public const nuint OurMarker = 0x504C5354;

    volatile bool _enabled = true;
    volatile bool _standAside;

    int _winVk;            // 0 = no Win key held
    bool _comboUsed;       // another key went down while Win was held
    bool _mouseUsed;       // a mouse button went down while Win was held
    bool _standingAside;   // captured when Win went down
    bool _swallowingEscUp;

    public bool Enabled { get => _enabled; set => _enabled = value; }
    public bool StandAside { get => _standAside; set => _standAside = value; }

    public KeyDecision OnKey(KeyInput k)
    {
        if (k.IsOurs)
            return KeyDecision.Pass;

        var isWin = k.VkCode is VkLWin or VkRWin;

        if (isWin && k.IsDown)
        {
            if (!k.IsRepeat || _winVk == 0)
            {
                _winVk = k.VkCode;
                _comboUsed = false;
                _mouseUsed = false;
                _standingAside = StandAside;
            }
            return KeyDecision.Pass;
        }

        if (isWin)
        {
            if (_winVk == 0)
                return KeyDecision.Pass;
            var ours = !_comboUsed && !_standingAside && Enabled;
            _winVk = 0;
            if (!ours)
                return KeyDecision.Pass;
            // Win+click: Windows would still open its own menu on release, so mask it, but open nothing.
            return new KeyDecision(true, !_mouseUsed, k.VkCode);
        }

        if (k.VkCode == VkEscape)
        {
            if (k.IsDown && _winVk == 0 && k.Mods == Modifiers.Ctrl && Enabled && !StandAside)
            {
                _swallowingEscUp = true;
                return new KeyDecision(true, true, 0);
            }
            if (!k.IsDown && _swallowingEscUp)
            {
                _swallowingEscUp = false;
                return new KeyDecision(true, false, 0);
            }
        }

        if (k.IsDown && _winVk != 0)
            _comboUsed = true;
        return KeyDecision.Pass;
    }

    /// <summary>A mouse button pressed while Win is held means Win was used as a modifier: no menu opens.</summary>
    public void OnMouseButtonDown()
    {
        if (_winVk != 0)
            _mouseUsed = true;
    }
}
