namespace PlainStart.Core.Input;

/// <summary>
/// Debounce that cannot starve: a request brings a far-off refresh forward to now + debounce, but
/// never pushes back a refresh that is already due sooner. Constant taskbar events therefore still
/// get a refresh within one debounce interval.
/// </summary>
public static class RefreshSchedule
{
    public static DateTime Request(DateTime now, DateTime scheduled, TimeSpan debounce)
    {
        var due = now + debounce;
        return scheduled <= due ? scheduled : due;
    }
}
