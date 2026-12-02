using PlainStart.Core.Placement;

namespace PlainStart.Tests.Placement;

public class MenuAnimationTests
{
    [Fact]
    public void Open_starts_invisible_and_lowered() =>
        Assert.Equal(new AnimationFrame(0, MenuAnimation.SlideDistance, false), MenuAnimation.Open(TimeSpan.Zero));

    [Fact]
    public void Open_ends_opaque_in_place_and_done() =>
        Assert.Equal(new AnimationFrame(1, 0, true), MenuAnimation.Open(MenuAnimation.OpenDuration));

    [Fact]
    public void Close_starts_opaque_and_ends_invisible() =>
        Assert.Equal((1.0, 0.0, true),
            (MenuAnimation.Close(TimeSpan.Zero).Opacity, MenuAnimation.Close(MenuAnimation.CloseDuration).Opacity, MenuAnimation.Close(MenuAnimation.CloseDuration).Done));

    [Fact]
    public void Open_eases_out_fast_start_slow_finish()
    {
        var quarter = MenuAnimation.Open(MenuAnimation.OpenDuration / 4).Opacity;
        Assert.True(quarter > 0.25, $"ease-out should be past 25% at a quarter of the time, was {quarter}");
    }

    [Fact]
    public void Open_opacity_never_decreases()
    {
        var last = -1.0;
        for (var ms = 0; ms <= 250; ms += 5)
        {
            var o = MenuAnimation.Open(TimeSpan.FromMilliseconds(ms)).Opacity;
            Assert.True(o >= last);
            last = o;
        }
    }

    [Fact]
    public void Past_the_end_stays_at_the_end() =>
        Assert.Equal(MenuAnimation.Open(MenuAnimation.OpenDuration), MenuAnimation.Open(TimeSpan.FromSeconds(5)));

    [Fact]
    public void Reversing_mid_close_resumes_open_from_same_opacity()
    {
        var half = MenuAnimation.Close(MenuAnimation.CloseDuration / 2).Opacity;
        var resume = MenuAnimation.OpenElapsedFor(half);
        Assert.Equal(half, MenuAnimation.Open(resume).Opacity, 2);
    }
}
