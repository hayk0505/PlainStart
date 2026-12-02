using PlainStart.Core.Placement;
using PlainStart.Core.Settings;

namespace PlainStart.Tests.Placement;

/// <summary>The menu opens next to the taskbar on whichever screen edge it is (3440×1440 screen, 48 px taskbar).</summary>
public class TaskbarEdgeTests
{
    const double Gap = MenuPlacement.Gap;
    static readonly RectD Monitor = new(0, 0, 3440, 1440);

    // ---- where the menu goes ----

    [Theory]
    [InlineData(MenuPosition.Left, 12)]
    [InlineData(MenuPosition.Center, 1230)]
    [InlineData(MenuPosition.Right, 3440 - 980 - 12)]
    public void Top_taskbar_puts_the_menu_under_it(MenuPosition position, double x)
    {
        var work = new RectD(0, 48, 3440, 1392);
        Assert.Equal(new RectD(x, 48 + Gap, 980, 730), MenuPlacement.Place(work, 980, 730, position, TaskbarEdge.Top));
    }

    [Theory]
    [InlineData(MenuPosition.Left, 12)]
    [InlineData(MenuPosition.Center, 355)]
    [InlineData(MenuPosition.Right, 1440 - 730 - 12)]
    public void Left_taskbar_puts_the_menu_beside_it_top_middle_or_bottom(MenuPosition position, double y)
    {
        var work = new RectD(48, 0, 3392, 1440);
        Assert.Equal(new RectD(48 + Gap, y, 980, 730), MenuPlacement.Place(work, 980, 730, position, TaskbarEdge.Left));
    }

    [Theory]
    [InlineData(MenuPosition.Left, 12)]
    [InlineData(MenuPosition.Center, 355)]
    [InlineData(MenuPosition.Right, 1440 - 730 - 12)]
    public void Right_taskbar_puts_the_menu_beside_it(MenuPosition position, double y)
    {
        var work = new RectD(0, 0, 3392, 1440);
        Assert.Equal(new RectD(3392 - 980 - Gap, y, 980, 730), MenuPlacement.Place(work, 980, 730, position, TaskbarEdge.Right));
    }

    [Theory]
    [InlineData(MenuPosition.Left)]
    [InlineData(MenuPosition.Center)]
    [InlineData(MenuPosition.Right)]
    public void Bottom_taskbar_is_as_before(MenuPosition position)
    {
        var work = new RectD(0, 0, 3440, 1392);
        Assert.Equal(MenuPlacement.Place(work, 980, 730, position), MenuPlacement.Place(work, 980, 730, position, TaskbarEdge.Bottom));
    }

    [Fact]
    public void Side_taskbar_size_is_clamped_to_the_work_area()
    {
        var work = new RectD(48, 0, 3392, 600);
        var r = MenuPlacement.Place(work, 980, 730, MenuPosition.Left, TaskbarEdge.Left);
        Assert.Equal(600 - 2 * Gap, r.Height);
        Assert.Equal(Gap, r.Y);
    }

    // ---- which edges can be dragged ----

    [Theory]
    [InlineData(TaskbarEdge.Top, MenuPosition.Left, ResizeEdges.Bottom | ResizeEdges.Right)]
    [InlineData(TaskbarEdge.Top, MenuPosition.Center, ResizeEdges.Bottom | ResizeEdges.Left | ResizeEdges.Right)]
    [InlineData(TaskbarEdge.Top, MenuPosition.Right, ResizeEdges.Bottom | ResizeEdges.Left)]
    [InlineData(TaskbarEdge.Left, MenuPosition.Left, ResizeEdges.Right | ResizeEdges.Bottom)]
    [InlineData(TaskbarEdge.Left, MenuPosition.Center, ResizeEdges.Right | ResizeEdges.Top | ResizeEdges.Bottom)]
    [InlineData(TaskbarEdge.Left, MenuPosition.Right, ResizeEdges.Right | ResizeEdges.Top)]
    [InlineData(TaskbarEdge.Right, MenuPosition.Left, ResizeEdges.Left | ResizeEdges.Bottom)]
    [InlineData(TaskbarEdge.Right, MenuPosition.Center, ResizeEdges.Left | ResizeEdges.Top | ResizeEdges.Bottom)]
    [InlineData(TaskbarEdge.Right, MenuPosition.Right, ResizeEdges.Left | ResizeEdges.Top)]
    [InlineData(TaskbarEdge.Bottom, MenuPosition.Left, ResizeEdges.Top | ResizeEdges.Right)]
    public void Resizable_edges_face_away_from_the_taskbar(TaskbarEdge edge, MenuPosition position, ResizeEdges expected) =>
        Assert.Equal(expected, MenuPlacement.ResizableEdges(position, edge));

    // ---- which way it slides in ----

    [Theory]
    [InlineData(TaskbarEdge.Bottom, 0, 1)]
    [InlineData(TaskbarEdge.Top, 0, -1)]
    [InlineData(TaskbarEdge.Left, -1, 0)]
    [InlineData(TaskbarEdge.Right, 1, 0)]
    public void Slides_in_from_the_taskbar(TaskbarEdge edge, int dx, int dy) =>
        Assert.Equal((dx, dy), MenuPlacement.SlideFrom(edge));

    // ---- finding the edge ----

    [Theory]
    [InlineData(0, 0, 3440, 48, TaskbarEdge.Top)]
    [InlineData(0, 1392, 3440, 48, TaskbarEdge.Bottom)]
    [InlineData(0, 0, 48, 1440, TaskbarEdge.Left)]
    [InlineData(3392, 0, 48, 1440, TaskbarEdge.Right)]
    public void Edge_from_the_taskbar_window(double x, double y, double w, double h, TaskbarEdge expected) =>
        Assert.Equal(expected, TaskbarEdges.Detect(Monitor, Monitor, startButton: null, taskbar: new RectD(x, y, w, h)));

    [Theory]
    [InlineData(0, 48, 3440, 1392, TaskbarEdge.Top)]
    [InlineData(0, 0, 3440, 1392, TaskbarEdge.Bottom)]
    [InlineData(48, 0, 3392, 1440, TaskbarEdge.Left)]
    [InlineData(0, 0, 3392, 1440, TaskbarEdge.Right)]
    [InlineData(0, 0, 3440, 1440, TaskbarEdge.Bottom)]
    public void Without_a_taskbar_window_the_free_area_tells(double x, double y, double w, double h, TaskbarEdge expected) =>
        Assert.Equal(expected, TaskbarEdges.Detect(Monitor, new RectD(x, y, w, h), startButton: null, taskbar: null));

    // A taskbar moved by a tool (the user's: Windows still reports it at the bottom) shows where it
    // really is through the Start button's position on screen.

    [Fact]
    public void Start_button_at_the_top_wins_over_what_windows_reports()
    {
        var reportedWork = new RectD(0, 0, 3440, 1392);
        var reportedTaskbar = new RectD(0, 1392, 3440, 48);
        var button = new RectD(1412, 0, 45, 48);
        Assert.Equal(TaskbarEdge.Top, TaskbarEdges.Detect(Monitor, reportedWork, button, reportedTaskbar));
    }

    [Theory]
    [InlineData(1412, 1392, TaskbarEdge.Bottom)]
    [InlineData(0, 700, TaskbarEdge.Left)]
    [InlineData(3392, 700, TaskbarEdge.Right)]
    public void Start_button_touching_one_edge_tells_the_edge(double x, double y, TaskbarEdge expected) =>
        Assert.Equal(expected, TaskbarEdges.Detect(Monitor, Monitor, new RectD(x, y, 48, 48), null));

    [Theory]
    // In a corner the button touches two edges: the taskbar window decides, else top/bottom.
    [InlineData(0, 0, 48, 1440, TaskbarEdge.Left)]
    [InlineData(0, 0, 3440, 48, TaskbarEdge.Top)]
    public void Start_button_in_a_corner_asks_the_taskbar_window(double x, double y, double w, double h, TaskbarEdge expected) =>
        Assert.Equal(expected, TaskbarEdges.Detect(Monitor, Monitor, new RectD(0, 0, 48, 48), new RectD(x, y, w, h)));

    [Fact]
    public void Start_button_in_a_corner_without_more_to_go_on_is_top_or_bottom() =>
        Assert.Equal(TaskbarEdge.Top, TaskbarEdges.Detect(Monitor, Monitor, new RectD(0, 0, 48, 48), null));

    [Fact]
    public void Start_button_far_from_every_edge_is_ignored() =>
        Assert.Equal(TaskbarEdge.Bottom, TaskbarEdges.Detect(Monitor, new RectD(0, 0, 3440, 1392), new RectD(1400, 600, 48, 48), null));

    // ---- the free area: clear of the taskbar where it really is ----

    [Fact]
    public void Free_area_starts_under_a_moved_top_taskbar()
    {
        var reportedWork = new RectD(0, 0, 3440, 1392);
        Assert.Equal(new RectD(0, 48, 3440, 1344), TaskbarEdges.FreeArea(reportedWork, TaskbarEdge.Top, new RectD(1412, 0, 45, 48)));
    }

    [Theory]
    [InlineData(TaskbarEdge.Bottom, 1412, 1392, 0, 0, 3440, 1392)]
    [InlineData(TaskbarEdge.Left, 0, 700, 48, 0, 3392, 1440)]
    [InlineData(TaskbarEdge.Right, 3392, 700, 0, 0, 3392, 1440)]
    public void Free_area_stops_at_the_taskbar(TaskbarEdge edge, double bx, double by, double x, double y, double w, double h) =>
        Assert.Equal(new RectD(x, y, w, h), TaskbarEdges.FreeArea(Monitor, edge, new RectD(bx, by, 48, 48)));

    [Fact]
    public void Free_area_without_a_start_button_is_the_work_area()
    {
        var work = new RectD(0, 48, 3440, 1392);
        Assert.Equal(work, TaskbarEdges.FreeArea(work, TaskbarEdge.Top, null));
    }

    [Fact]
    public void Taskbar_on_a_second_monitor()
    {
        var monitor = new RectD(3440, 0, 1920, 1080);
        Assert.Equal(TaskbarEdge.Top, TaskbarEdges.Detect(monitor, monitor, null, new RectD(3440, 0, 1920, 48)));
        Assert.Equal(TaskbarEdge.Right, TaskbarEdges.Detect(monitor, monitor, null, new RectD(5312, 0, 48, 1080)));
    }
}
