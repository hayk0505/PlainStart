using PlainStart.Core.Placement;
using PlainStart.Core.Settings;

namespace PlainStart.Tests.Placement;

/// <summary>
/// Like Windows 11's own Start menu, the menu floats 12 px above the taskbar and, when it is at the
/// left or right, 12 px from the screen edge.
/// </summary>
public class MenuPlacementTests
{
    static readonly RectD Work = new(0, 0, 3440, 1392);

    [Fact]
    public void Gap_is_twelve() => Assert.Equal(12, MenuPlacement.Gap);

    [Fact]
    public void Bottom_left_with_saved_size() =>
        Assert.Equal(new RectD(12, 650, 980, 730), MenuPlacement.BottomLeft(Work, 980, 730));

    [Fact]
    public void Clamped_to_work_area_minus_gaps() =>
        Assert.Equal(new RectD(12, 12, 1256, 656), MenuPlacement.BottomLeft(new RectD(0, 0, 1280, 680), 1640, 730));

    [Fact]
    public void Clamped_to_minimum() =>
        Assert.Equal(new RectD(12, 980, 640, 400), MenuPlacement.BottomLeft(Work, 100, 100));

    [Fact]
    public void Offset_work_area_on_second_monitor() =>
        Assert.Equal(new RectD(3452, 650, 980, 730), MenuPlacement.BottomLeft(new RectD(3440, 0, 2560, 1392), 980, 730));

    [Fact]
    public void Work_area_smaller_than_minimum_wins() =>
        Assert.Equal(new RectD(12, 12, 576, 276), MenuPlacement.BottomLeft(new RectD(0, 0, 600, 300), 980, 730));

    [Fact]
    public void Invalid_saved_size_uses_minimum() =>
        Assert.Equal(new RectD(12, 980, 640, 400), MenuPlacement.BottomLeft(Work, double.NaN, -5));

    [Fact]
    public void Left_position_is_bottom_left() =>
        Assert.Equal(MenuPlacement.BottomLeft(Work, 980, 730), MenuPlacement.Place(Work, 980, 730, MenuPosition.Left));

    [Fact]
    public void Center_position_is_horizontally_centered() =>
        Assert.Equal(new RectD(1230, 650, 980, 730), MenuPlacement.Place(Work, 980, 730, MenuPosition.Center));

    [Fact]
    public void Right_position_keeps_gap_from_right_edge() =>
        Assert.Equal(new RectD(2448, 650, 980, 730), MenuPlacement.Place(Work, 980, 730, MenuPosition.Right));

    [Fact]
    public void Center_on_second_monitor() =>
        Assert.Equal(new RectD(4230, 650, 980, 730), MenuPlacement.Place(new RectD(3440, 0, 2560, 1392), 980, 730, MenuPosition.Center));

    [Fact]
    public void Center_clamped_to_work_area_keeps_gaps() =>
        Assert.Equal(new RectD(12, 12, 1256, 656), MenuPlacement.Place(new RectD(0, 0, 1280, 680), 1640, 730, MenuPosition.Center));

    [Theory]
    [InlineData(MenuPosition.Left)]
    [InlineData(MenuPosition.Center)]
    [InlineData(MenuPosition.Right)]
    public void Bottom_edge_floats_above_taskbar(MenuPosition position)
    {
        var r = MenuPlacement.Place(Work, 980, 730, position);
        Assert.Equal(Work.Y + Work.Height - MenuPlacement.Gap, r.Y + r.Height);
    }

    [Theory]
    [InlineData(MenuPosition.Left, ResizeEdges.Top | ResizeEdges.Right)]
    [InlineData(MenuPosition.Center, ResizeEdges.Top | ResizeEdges.Left | ResizeEdges.Right)]
    [InlineData(MenuPosition.Right, ResizeEdges.Top | ResizeEdges.Left)]
    public void Resizable_edges_are_the_free_ones(MenuPosition position, ResizeEdges expected) =>
        Assert.Equal(expected, MenuPlacement.ResizableEdges(position));
}
