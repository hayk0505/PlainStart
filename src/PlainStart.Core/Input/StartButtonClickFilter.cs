namespace PlainStart.Core.Input;

/// <summary>
/// Decides whether a left click lands on a taskbar Start button and should open PlainStart.
/// Called on the hook thread; <see cref="SetButtons(IReadOnlyList{ScreenRect}, long)"/>,
/// <see cref="BeginRefresh"/> and <see cref="MarkStale"/> come from other threads. When the button
/// positions may be out of date, clicks go to Windows: swallowing a click meant for something else
/// is worse than a missed takeover.
/// </summary>
public sealed class StartButtonClickFilter
{
    volatile ScreenRect[] _buttons = [];
    volatile bool _stale;
    volatile bool _enabled = true;
    volatile bool _standAside;
    long _generation;
    long _stalePasses;
    bool _swallowingUp;

    public bool Enabled { get => _enabled; set => _enabled = value; }
    public bool StandAside { get => _standAside; set => _standAside = value; }
    public bool IsStale => _stale;

    /// <summary>The Start buttons' positions on screen, as last found (one per taskbar).</summary>
    public IReadOnlyList<ScreenRect> Buttons => _buttons;

    /// <summary>Start-button clicks handed to Windows because the position was unsure (diagnostics).</summary>
    public long StalePasses => Interlocked.Read(ref _stalePasses);

    /// <summary>Call before querying the button positions; pass the result to <see cref="SetButtons(IReadOnlyList{ScreenRect}, long)"/>.</summary>
    public long BeginRefresh() => Interlocked.Read(ref _generation);

    /// <summary>
    /// Stores freshly queried positions. They only count as current if nothing marked the taskbar
    /// as changed since <paramref name="generation"/> was taken.
    /// </summary>
    public void SetButtons(IReadOnlyList<ScreenRect> rects, long generation)
    {
        _buttons = rects.ToArray();
        if (Interlocked.Read(ref _generation) == generation)
            _stale = false;
    }

    /// <summary>Stores positions unconditionally as current.</summary>
    public void SetButtons(IReadOnlyList<ScreenRect> rects) => SetButtons(rects, Interlocked.Read(ref _generation));

    /// <summary>The taskbar changed: pass clicks to Windows until the next refresh completes.</summary>
    public void MarkStale()
    {
        Interlocked.Increment(ref _generation);
        _stale = true;
    }

    public MouseDecision OnLeftDown(int x, int y)
    {
        if (!Enabled || StandAside)
            return MouseDecision.Pass;
        if (_stale)
        {
            foreach (var b in _buttons)
            {
                if (b.Contains(x, y))
                {
                    Interlocked.Increment(ref _stalePasses);
                    break;
                }
            }
            return MouseDecision.Pass;
        }
        foreach (var b in _buttons)
        {
            if (b.Contains(x, y))
            {
                _swallowingUp = true;
                return new MouseDecision(true, true, b);
            }
        }
        return MouseDecision.Pass;
    }

    public MouseDecision OnLeftUp()
    {
        if (!_swallowingUp)
            return MouseDecision.Pass;
        _swallowingUp = false;
        return new MouseDecision(true, false, null);
    }
}
