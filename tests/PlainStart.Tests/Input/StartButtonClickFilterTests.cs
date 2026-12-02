using PlainStart.Core.Input;

namespace PlainStart.Tests.Input;

public class StartButtonClickFilterTests
{
    static readonly ScreenRect Btn = new(0, 1392, 48, 1440), Btn2 = new(3440, 1392, 3488, 1440);

    [Fact]
    public void Click_inside_swallows_pair_and_toggles()
    {
        var f = new StartButtonClickFilter();
        f.SetButtons(new[] { Btn });
        Assert.Equal(new MouseDecision(true, true, Btn), f.OnLeftDown(10, 1420));
        Assert.Equal(new MouseDecision(true, false, null), f.OnLeftUp());
    }

    [Fact]
    public void Click_outside_passes()
    {
        var f = new StartButtonClickFilter();
        f.SetButtons(new[] { Btn });
        Assert.Equal(MouseDecision.Pass, f.OnLeftDown(100, 1420));
        Assert.Equal(MouseDecision.Pass, f.OnLeftUp());
    }

    [Fact]
    public void Right_and_bottom_edges_are_exclusive()
    {
        var f = new StartButtonClickFilter();
        f.SetButtons(new[] { Btn });
        Assert.Equal(MouseDecision.Pass, f.OnLeftDown(48, 1420));
    }

    [Fact]
    public void Second_monitor_button_reported()
    {
        var f = new StartButtonClickFilter();
        f.SetButtons(new[] { Btn, Btn2 });
        Assert.Equal(Btn2, f.OnLeftDown(3450, 1400).Button);
    }

    [Fact]
    public void No_buttons_known_passes() => Assert.Equal(MouseDecision.Pass, new StartButtonClickFilter().OnLeftDown(10, 1420));

    [Fact]
    public void Stale_passes_until_refreshed()
    {
        var f = new StartButtonClickFilter();
        f.SetButtons(new[] { Btn });
        f.MarkStale();
        Assert.Equal(MouseDecision.Pass, f.OnLeftDown(10, 1420));
        f.OnLeftUp();
        f.SetButtons(new[] { Btn });
        Assert.True(f.OnLeftDown(10, 1420).Toggle);
    }

    [Fact]
    public void Taskbar_change_during_refresh_keeps_buttons_stale()
    {
        var f = new StartButtonClickFilter();
        f.SetButtons(new[] { Btn });
        var generation = f.BeginRefresh();
        f.MarkStale();                       // a taskbar button appeared while UIA was querying
        f.SetButtons(new[] { Btn }, generation);
        Assert.True(f.IsStale);
        Assert.Equal(MouseDecision.Pass, f.OnLeftDown(10, 1420));
    }

    [Fact]
    public void Refresh_with_no_change_in_between_clears_stale()
    {
        var f = new StartButtonClickFilter();
        f.MarkStale();
        var generation = f.BeginRefresh();
        f.SetButtons(new[] { Btn }, generation);
        Assert.False(f.IsStale);
        Assert.True(f.OnLeftDown(10, 1420).Toggle);
    }

    [Fact]
    public void Start_clicks_passed_while_stale_are_counted()
    {
        var f = new StartButtonClickFilter();
        f.SetButtons(new[] { Btn });
        f.MarkStale();
        f.OnLeftDown(10, 1420);   // on the Start button, but position unsure → Windows gets it
        f.OnLeftDown(100, 1420);  // elsewhere: not counted
        Assert.Equal(1, f.StalePasses);
    }

    [Fact]
    public void Disabled_or_standing_aside_passes()
    {
        var f = new StartButtonClickFilter { Enabled = false };
        f.SetButtons(new[] { Btn });
        Assert.Equal(MouseDecision.Pass, f.OnLeftDown(10, 1420));
        f.Enabled = true;
        f.StandAside = true;
        Assert.Equal(MouseDecision.Pass, f.OnLeftDown(10, 1420));
    }
}
