namespace PlainStart.Core.Placement;

/// <param name="Opacity">0 (invisible) to 1 (opaque).</param>
/// <param name="Offset">How far below its final position the menu is drawn, in DIPs.</param>
/// <param name="Done">The animation has finished.</param>
public readonly record struct AnimationFrame(double Opacity, double Offset, bool Done);

/// <summary>
/// Open/close motion in the spirit of Windows 11's Start menu: on open it fades in while rising a
/// few pixels (ease-out), on close it fades out quickly while sinking slightly (ease-in).
/// </summary>
public static class MenuAnimation
{
    public static readonly TimeSpan OpenDuration = TimeSpan.FromMilliseconds(200);
    public static readonly TimeSpan CloseDuration = TimeSpan.FromMilliseconds(120);
    public const double SlideDistance = 12;

    public static AnimationFrame Open(TimeSpan elapsed)
    {
        var p = Progress(elapsed, OpenDuration);
        var eased = 1 - Math.Pow(1 - p, 3); // ease-out cubic
        return new AnimationFrame(eased, SlideDistance * (1 - eased), p >= 1);
    }

    public static AnimationFrame Close(TimeSpan elapsed)
    {
        var p = Progress(elapsed, CloseDuration);
        var eased = p * p; // ease-in quad
        return new AnimationFrame(1 - eased, SlideDistance / 2 * eased, p >= 1);
    }

    /// <summary>Where to start an open animation so it continues from <paramref name="opacity"/> (reversing a close).</summary>
    public static TimeSpan OpenElapsedFor(double opacity)
    {
        var o = Math.Clamp(opacity, 0, 1);
        var p = 1 - Math.Cbrt(1 - o);
        return TimeSpan.FromTicks((long)(OpenDuration.Ticks * p));
    }

    static double Progress(TimeSpan elapsed, TimeSpan duration) =>
        duration <= TimeSpan.Zero ? 1 : Math.Clamp(elapsed.TotalMilliseconds / duration.TotalMilliseconds, 0, 1);
}
