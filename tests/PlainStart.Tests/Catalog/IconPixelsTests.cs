using PlainStart.Core.Catalog;

namespace PlainStart.Tests.Catalog;

public class IconPixelsTests
{
    // BGRA byte order, one pixel = 4 bytes.
    [Fact]
    public void Premultiplied_when_no_channel_exceeds_alpha() =>
        Assert.True(IconPixels.IsPremultiplied(new byte[] { 0, 0, 0, 0, 40, 60, 80, 128, 255, 255, 255, 255 }));

    [Fact]
    public void Straight_when_a_translucent_pixel_is_brighter_than_its_alpha() =>
        Assert.False(IconPixels.IsPremultiplied(new byte[] { 255, 255, 255, 64, 10, 10, 10, 255 }));

    [Fact]
    public void Premultiply_scales_colors_by_alpha()
    {
        var px = new byte[] { 255, 128, 0, 128, 10, 20, 30, 255, 200, 200, 200, 0 };
        IconPixels.Premultiply(px);
        Assert.Equal(new byte[] { 128, 64, 0, 128, 10, 20, 30, 255, 0, 0, 0, 0 }, px);
    }

    [Fact]
    public void Fully_opaque_or_empty_image_counts_as_premultiplied() =>
        Assert.True(IconPixels.IsPremultiplied(new byte[] { 1, 2, 3, 255, 0, 0, 0, 0 }));
}
