using PlainStart.Core.Input;

namespace PlainStart.Tests.Input;

public class RefreshScheduleTests
{
    static readonly DateTime Now = new(2026, 11, 25, 18, 0, 0, DateTimeKind.Utc);
    static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(150);

    [Fact]
    public void Far_scheduled_refresh_is_brought_forward() =>
        Assert.Equal(Now + Debounce, RefreshSchedule.Request(Now, Now.AddSeconds(10), Debounce));

    [Fact]
    public void Refresh_already_due_soon_is_not_postponed() =>
        Assert.Equal(Now.AddMilliseconds(50), RefreshSchedule.Request(Now, Now.AddMilliseconds(50), Debounce));

    [Fact]
    public void Overdue_refresh_stays_due() =>
        Assert.Equal(Now.AddSeconds(-1), RefreshSchedule.Request(Now, Now.AddSeconds(-1), Debounce));

    [Fact]
    public void Constant_events_cannot_starve_the_refresh()
    {
        // An event every 50 ms for a second: the refresh still happens 150 ms after the first one.
        var scheduled = Now.AddSeconds(10);
        for (var t = 0; t <= 1000; t += 50)
            scheduled = RefreshSchedule.Request(Now.AddMilliseconds(t), scheduled, Debounce);
        Assert.True(scheduled <= Now + Debounce);
    }
}
